// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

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
    /// Capture and replay that swipe (including flick) the <see cref="UnityEngine.GameObject"/>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="DragAction"/> instead if you need parallel drag-and-drop action.
    /// </remarks>
    [YamlObject(NamingConvention.LowerCamelCase)]
    public partial struct SwipeAction : IMultiFrameReplayableAction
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
        /// Notes for the swipe object and/or position.
        /// It can be used as additional information for buttons with multiple responsibilities or when the position is meaningful.
        /// Ignored during replays.
        /// </summary>
        public string? Notes { get; set; }

        /// <inheritdoc/>
        public int FrameCount { get; set; }

        /// <inheritdoc/>
        public float UnscaledTime { get; set; }

        /// <inheritdoc/>
        public string? Screenshot { get; set; }

        /// <inheritdoc/>
        public float Duration { get; set; }

        /// <inheritdoc/>
        public int DurationFrames { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public DelayType DelayType => DelayType.DelayBeforeAction;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public bool IgnoreClipping => false;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public uint ReplaySequence { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public string? IconText => SwipeTarget.Name;

        [YamlConstructor]
        internal SwipeAction(IReplayableObject swipeTarget, Vector2 beginPosition, Vector2 endPosition, string? notes,
            int frameCount, float unscaledTime, string? screenshot, float duration, int durationFrames)
        {
            SwipeTarget = swipeTarget;
            BeginPosition = beginPosition;
            EndPosition = endPosition;
            Notes = notes;
            FrameCount = frameCount;
            UnscaledTime = unscaledTime;
            Screenshot = screenshot;
            Duration = duration;
            DurationFrames = durationFrames;
            ReplaySequence = 0;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="gameObject">Swipe target <see cref="UnityEngine.GameObject"/></param>
        /// <param name="beginPosition">Begin swipe screen position</param>
        /// <param name="endPosition">End swipe (drop) screen position</param>
        /// <param name="duration">Duration of the swipe action (begin to end) in seconds</param>
        /// <param name="durationFrames">Duration of the swipe action (begin to end) in frames</param>
        /// <param name="notes">Notes for the click object and/or position</param>
        public SwipeAction(GameObject gameObject, Vector2 beginPosition, Vector2 endPosition, float duration,
            int durationFrames, string? notes = null)
        {
            SwipeTarget = new ReplayableObject(gameObject);
            BeginPosition = beginPosition;
            EndPosition = endPosition;
            Duration = duration;
            DurationFrames = durationFrames;
            Notes = notes;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
        }

        /// <inheritdoc/>
        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            IGameObjectMatcher matcher = new ComponentMatcher(name: SwipeTarget.Name, path: SwipeTarget.Path);
            var finder = controller.Finder;
            var result = await finder.FindByMatcherAsync(matcher, interactable: true,
                cancellationToken: cancellationToken);

            var scaledBeginPosition = controller.GetScaledScreenPosition(BeginPosition);
            var scaledEndPosition = controller.GetScaledScreenPosition(EndPosition);
            var distance = Vector2.Distance(scaledBeginPosition, scaledEndPosition);
            var swipeSpeed = distance / Duration;
            var beginPositionRaycastResult = new RaycastResult()
            {
                gameObject = result.GameObject,
                screenPosition = scaledBeginPosition
            };

            var @operator = controller.OperatorPool.Rent<UguiDragAndDropOperator>();
            try
            {
                await @operator.OperateAsync(result.GameObject, destination: scaledEndPosition,
                    dragSpeed: (int)swipeSpeed, raycastResult: beginPositionRaycastResult,
                    cancellationToken: cancellationToken);
            }
            finally
            {
                controller.OperatorPool.Return(@operator);
            }
        }
    }
}
