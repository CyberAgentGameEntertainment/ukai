// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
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
        public DragAction()
        {
        }
#pragma warning restore CS8618

        [YamlConstructor]
        internal DragAction(IReplayableObject dragTarget, Vector2 beginPosition, Vector2 endPosition, string? notes,
            int frameCount, float unscaledTime, string? screenshot, uint actionId, ParallelActionPhase actionPhase,
            float duration)
        {
            DragTarget = dragTarget;
            BeginPosition = beginPosition;
            EndPosition = endPosition;
            Notes = notes;
            FrameCount = frameCount;
            UnscaledTime = unscaledTime;
            Screenshot = screenshot;
            ActionId = actionId;
            ActionPhase = actionPhase;
            Duration = duration;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="gameObject">Drag target <see cref="UnityEngine.GameObject"/></param>
        /// <param name="beginPosition">Begin drag screen position</param>
        /// <param name="notes">Notes for the click object and/or position</param>
        public DragAction(GameObject gameObject, Vector2 beginPosition, string? notes = null)
        {
            DragTarget = new ReplayableObject(gameObject);
            BeginPosition = beginPosition;
            EndPosition = default; // Set in CreateEndAction method.
            Notes = notes;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
            ActionPhase = ParallelActionPhase.Start;
            Duration = 0f; // Set in CreateEndAction method.
        }

        /// <summary>
        /// Set end drag state.
        /// </summary>
        /// <param name="endPosition">End drag (drop) screen position</param>
        /// <param name="notes">Notes for the click object and/or position</param>
        [Obsolete("Use CreateEndAction(Vector2, string) instead. This overwrites the action, which may still be waiting to be captured.")]
        public void EndAction(Vector2 endPosition, string? notes = null)
        {
            EndPosition = endPosition;
            if (!string.IsNullOrEmpty(notes))
            {
                Notes = notes;
            }

            ActionPhase = ParallelActionPhase.End;
            Duration = Time.unscaledTime - UnscaledTime;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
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
        /// <param name="notes">Notes for the click object and/or position</param>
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
        public override async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            UguiDragAndDropOperator? dragAndDropOperator = null;

            try
            {
                if (PairedAction is not DragAction endAction)
                {
                    throw new InvalidOperationException(
                        $"Must be paired with an End entry of type {nameof(DragAction)}, but was {PairedAction?.GetType().Name ?? "null"}.");
                }

                IGameObjectMatcher matcher = new ComponentMatcher(name: DragTarget.Name, path: DragTarget.Path);
                var finder = controller.Finder;
                var result = await finder.FindByMatcherAsync(matcher, interactable: true,
                    cancellationToken: cancellationToken);

                var scaledBeginPosition = controller.GetScaledScreenPosition(BeginPosition);
                var scaledEndPosition = controller.GetScaledScreenPosition(endAction.EndPosition);
                var distance = Vector2.Distance(scaledBeginPosition, scaledEndPosition);
                var dragSpeed = distance / endAction.Duration;
                var beginPositionRaycastResult = new RaycastResult()
                {
                    gameObject = result.GameObject,
                    screenPosition = scaledBeginPosition
                };

                dragAndDropOperator = controller.OperatorPool.Rent<UguiDragAndDropOperator>();
                await dragAndDropOperator.OperateAsync(result.GameObject, destination: scaledEndPosition,
                    dragSpeed: (int)dragSpeed, raycastResult: beginPositionRaycastResult,
                    cancellationToken: cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw; // stop replaying
            }
            catch (Exception e)
            {
                controller.OnError(e, this); // instead of throwing an exception
            }
            finally
            {
                controller.OperatorPool.Return(dragAndDropOperator);
            }
        }
    }
}
