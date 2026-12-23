// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Ukai.ReplayableActions.Objects;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using UnityEngine;
using UnityEngine.EventSystems;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Capture and replay that drag, flick, and swipe the <see cref="UnityEngine.GameObject"/>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="SwipeAction"/> instead if you need serial swipe/flick action.
    /// </remarks>
    [YamlObject]
    public partial class DragAction : ParallelReplayableAction
    {
        /// <summary>
        /// Drag target <c>GameObject</c>.
        /// </summary>
        public IReplayableObject DragTarget { get; set; }

        /// <summary>
        /// Begin drag screen position.
        /// </summary>
        public Vector2 BeginPosition { get; set; }

        /// <summary>
        /// End drag (drop) screen position.
        /// </summary>
        public Vector2 EndPosition { get; set; }

        /// <summary>
        /// Whether the replay keeps the aspect ratio of the drag vector (e.g., for an on-screen stick):
        /// the end position is the scaled begin position plus the captured drag vector scaled by the short side ratio
        /// of the screen resolution at capture and playback.
        /// If <c>false</c>, the begin and end positions are each scaled per axis.
        /// </summary>
        public bool FixedAspectRatio { get; set; }

        /// <summary>
        /// Notes for the drag object and/or position.
        /// It can be used as additional information for buttons with multiple responsibilities or when the position is meaningful.
        /// Ignored during replays.
        /// </summary>
        public string? Notes { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override DelayType DelayType => DelayType.DelayBeforeAction;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override bool IgnoreClipping => false;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override string IconText => DragTarget.Name;

        /// <summary>
        /// Constructor that leaves every property at its default value.
        /// </summary>
#pragma warning disable CS8618
        [YamlConstructor]
        public DragAction()
        {
        }
#pragma warning restore CS8618

        /// <summary>
        /// Constructor to use when capturing an action.
        /// You must call it from <c>OnBeginDrag</c>, and capture the action created by <see cref="CreateEndAction(Vector2,string)"/> in <c>OnEndDrag</c>.
        /// </summary>
        /// <param name="gameObject">Drag target <see cref="UnityEngine.GameObject"/></param>
        /// <param name="beginPosition">Begin drag screen position</param>
        /// <param name="fixedAspectRatio">Whether the replay keeps the aspect ratio of the drag vector</param>
        /// <param name="notes">Notes for the drag object and/or position</param>
        public DragAction(GameObject gameObject, Vector2 beginPosition, bool fixedAspectRatio = false,
            string? notes = null)
        {
            DragTarget = new ReplayableObject(gameObject);
            BeginPosition = beginPosition;
            EndPosition = default; // Set in CreateEndAction method.
            FixedAspectRatio = fixedAspectRatio;
            Notes = notes;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
            ActionPhase = ParallelActionPhase.Start;
            Duration = 0f; // Set in CreateEndAction method.
        }

        /// <summary>
        /// Not supported because the end drag action needs the end position.
        /// Use <see cref="CreateEndAction(Vector2,string)"/> instead.
        /// </summary>
        /// <exception cref="InvalidOperationException">Always thrown.</exception>
        public override ParallelReplayableAction CreateEndAction() =>
            throw new InvalidOperationException($"Use {nameof(CreateEndAction)}({nameof(Vector2)}, string) instead.");

        /// <summary>
        /// Create the end drag action of this action, leaving this action unchanged.
        /// </summary>
        /// <param name="endPosition">End drag (drop) screen position</param>
        /// <param name="notes">Notes for the drag object and/or position</param>
        /// <returns>A new action in the <c>End</c> phase with the same <see cref="ParallelReplayableAction.ActionId"/></returns>
        /// <seealso cref="ParallelReplayableAction.CreateEndAction"/>
        public DragAction CreateEndAction(Vector2 endPosition, string? notes = null)
        {
            var endAction = (DragAction)base.CreateEndAction();
            endAction.EndPosition = endPosition;
            if (!string.IsNullOrEmpty(notes))
            {
                endAction.Notes = notes;
            }

            return endAction;
        }

        /// <inheritdoc/>
        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            try
            {
                if (PairedAction is not DragAction endAction)
                {
                    throw new InvalidOperationException(
                        $"Must be paired with an End entry of type {nameof(DragAction)}, but was {PairedAction?.GetType().Name ?? "null"}.");
                }

                var speedFactor = controller.DragSpeedFactor; // of this Start entry, so read before awaiting
                IGameObjectMatcher matcher = new ComponentMatcher(name: DragTarget.Name, path: DragTarget.Path);
                var finder = controller.Finder;
                var result = await finder.FindByMatcherAsync(matcher, interactable: true,
                    cancellationToken: cancellationToken);

                var scaledBeginPosition = controller.GetScaledScreenPosition(BeginPosition);
                // Read from this Start entry rather than endAction, so a hand-edited End entry cannot change the replay.
                var scaledEndPosition = FixedAspectRatio
                    ? controller.GetScaledScreenEndPositionWithFixedAspectRatio(BeginPosition, endAction.EndPosition)
                    : controller.GetScaledScreenPosition(endAction.EndPosition);
                var distance = Vector2.Distance(scaledBeginPosition, scaledEndPosition);
                // 0 selects the operator's default speed, which a speed under 1 px/s must not truncate to.
                var dragSpeed = endAction.Duration > 0f
                    ? Math.Max(1, (int)(distance / endAction.Duration * speedFactor))
                    : 0;
                var beginPositionRaycastResult = new RaycastResult()
                {
                    gameObject = result.GameObject,
                    screenPosition = scaledBeginPosition
                };

                var @operator = controller.OperatorPool.Rent<UguiDragAndDropOperator>();
                try
                {
                    await @operator.OperateAsync(result.GameObject, destination: scaledEndPosition,
                        dragSpeed: dragSpeed, raycastResult: beginPositionRaycastResult,
                        cancellationToken: cancellationToken);
                }
                finally
                {
                    controller.OperatorPool.Return(@operator);
                }
            }
            catch (OperationCanceledException)
            {
                throw; // stop replaying
            }
            catch (Exception e)
            {
                controller.OnError(e, this); // instead of throwing an exception
            }
        }
    }
}
