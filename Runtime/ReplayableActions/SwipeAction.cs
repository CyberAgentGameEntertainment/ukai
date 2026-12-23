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
    /// Capture and replay that swipe (including flick) the <see cref="UnityEngine.GameObject"/>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="DragAction"/> instead if you need parallel drag-and-drop action.
    /// </remarks>
    [YamlObject]
    public partial class SwipeAction : MultiFrameReplayableAction
    {
        /// <summary>
        /// Swipe target <c>GameObject</c>.
        /// </summary>
        public IReplayableObject SwipeTarget { get; set; }

        /// <summary>
        /// Begin swipe screen position.
        /// </summary>
        public Vector2 BeginPosition { get; set; }

        /// <summary>
        /// End swipe (drop) screen position.
        /// </summary>
        public Vector2 EndPosition { get; set; }

        /// <summary>
        /// Whether the replay keeps the aspect ratio of the swipe vector (e.g., for an on-screen stick):
        /// the end position is the scaled begin position plus the captured swipe vector scaled by the short side ratio
        /// of the screen resolution at capture and playback.
        /// If <c>false</c>, the begin and end positions are each scaled per axis.
        /// </summary>
        public bool FixedAspectRatio { get; set; }

        /// <summary>
        /// Notes for the swipe object and/or position.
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
        public override string IconText => SwipeTarget.Name;

        /// <summary>
        /// Constructor that leaves every property at its default value.
        /// </summary>
#pragma warning disable CS8618
        [YamlConstructor]
        public SwipeAction()
        {
        }
#pragma warning restore CS8618

        /// <summary>
        /// Constructor to use when capturing an action.
        /// You must call it when the swipe ends, because <c>FrameCount</c> and <c>UnscaledTime</c> are the end time of the action.
        /// </summary>
        /// <param name="gameObject">Swipe target <see cref="UnityEngine.GameObject"/></param>
        /// <param name="beginPosition">Begin swipe screen position</param>
        /// <param name="endPosition">End swipe (drop) screen position</param>
        /// <param name="duration">Duration of the action (start to end) in seconds.</param>
        /// <param name="durationFrames">Duration of the action (start to end) in frames.</param>
        /// <param name="fixedAspectRatio">Whether the replay keeps the aspect ratio of the swipe vector</param>
        /// <param name="notes">Notes for the swipe object and/or position</param>
        public SwipeAction(GameObject gameObject, Vector2 beginPosition, Vector2 endPosition, float duration,
            int durationFrames, bool fixedAspectRatio = false, string? notes = null)
        {
            SwipeTarget = new ReplayableObject(gameObject);
            BeginPosition = beginPosition;
            EndPosition = endPosition;
            Duration = duration;
            DurationFrames = durationFrames;
            FixedAspectRatio = fixedAspectRatio;
            Notes = notes;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        /// <inheritdoc/>
        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            var speedFactor = controller.DragSpeedFactor; // read before awaiting
            IGameObjectMatcher matcher = new ComponentMatcher(name: SwipeTarget.Name, path: SwipeTarget.Path);
            var finder = controller.Finder;
            var result = await finder.FindByMatcherAsync(matcher, interactable: true,
                cancellationToken: cancellationToken);

            var scaledBeginPosition = controller.GetScaledScreenPosition(BeginPosition);
            var scaledEndPosition = FixedAspectRatio
                ? controller.GetScaledScreenEndPositionWithFixedAspectRatio(BeginPosition, EndPosition)
                : controller.GetScaledScreenPosition(EndPosition);
            var distance = Vector2.Distance(scaledBeginPosition, scaledEndPosition);
            // 0 selects the operator's default speed, which a speed under 1 px/s must not truncate to.
            var swipeSpeed = Duration > 0f ? Math.Max(1, (int)(distance / Duration * speedFactor)) : 0;
            var beginPositionRaycastResult = new RaycastResult()
            {
                gameObject = result.GameObject,
                screenPosition = scaledBeginPosition
            };

            var @operator = controller.OperatorPool.Rent<UguiDragAndDropOperator>();
            try
            {
                await @operator.OperateAsync(result.GameObject, destination: scaledEndPosition,
                    dragSpeed: swipeSpeed, raycastResult: beginPositionRaycastResult,
                    cancellationToken: cancellationToken);
            }
            finally
            {
                controller.OperatorPool.Return(@operator);
            }
        }
    }
}
