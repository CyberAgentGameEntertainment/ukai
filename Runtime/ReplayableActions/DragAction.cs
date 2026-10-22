// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions.Objects;
using Ukai.ReplayableActions.Utils;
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
    public partial class DragAction : IParallelReplayableAction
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
        public int FrameCount { get; set; }

        /// <inheritdoc/>
        public float UnscaledTime { get; set; }

        /// <inheritdoc/>
        public string? Screenshot { get; set; }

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
        public string IconText => DragTarget.Name;

        /// <inheritdoc/>
        public int ActionId { get; set; }

        /// <inheritdoc/>
        public ParallelActionPhase ActionPhase { get; set; }

        /// <inheritdoc/>
        public float Duration { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public bool Invalid { get; set; }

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
            int frameCount, float unscaledTime, string? screenshot, int actionId, ParallelActionPhase actionPhase,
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
            Invalid = false;
            ReplaySequence = 0;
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
            EndPosition = default; // Set in EndDrag method.
            Notes = notes;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
            ActionId = ParallelActionHelper.GetNextActionId();
            ActionPhase = ParallelActionPhase.Start;
            Duration = 0f; // Set in EndDrag method.
            Invalid = false;
        }

        /// <summary>
        /// Set end drag state.
        /// </summary>
        /// <remarks>
        /// Use <see cref="CreateEndAction"/> instead when the capture of this action is not awaited.
        /// </remarks>
        /// <param name="endPosition">End drag (drop) screen position</param>
        /// <param name="notes">Notes for the click object and/or position</param>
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
        /// Create the end drag action of this action, leaving this action unchanged.
        /// </summary>
        /// <remarks>
        /// Use this instead of <see cref="EndAction"/> when the capture of this action is not awaited:
        /// <see cref="CaptureController.CaptureActionAsync(IReplayableAction,bool,System.Threading.CancellationToken)"/>
        /// can serialize this action after <see cref="EndAction"/> has already overwritten it with the end state.
        /// </remarks>
        /// <param name="endPosition">End drag (drop) screen position</param>
        /// <param name="notes">Notes for the click object and/or position</param>
        /// <returns>A new action in the <c>End</c> phase with the same <see cref="ActionId"/></returns>
        public DragAction CreateEndAction(Vector2 endPosition, string? notes = null)
        {
            var endAction = (DragAction)MemberwiseClone();
            endAction.EndAction(endPosition, notes);
            return endAction;
        }

        /// <inheritdoc/>
        public void CancelAction()
        {
            Notes = "Cancelled";
            ActionPhase = ParallelActionPhase.Cancel;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
        }

        /// <inheritdoc/>
        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            UguiDragAndDropOperator? dragAndDropOperator = null;

            try
            {
                IGameObjectMatcher matcher = new ComponentMatcher(name: DragTarget.Name, path: DragTarget.Path);
                var finder = controller.Finder;
                var result = await finder.FindByMatcherAsync(matcher, interactable: true,
                    cancellationToken: cancellationToken);

                var scaledBeginPosition = controller.GetScaledScreenPosition(BeginPosition);
                var scaledEndPosition = controller.GetScaledScreenPosition(EndPosition);
                var distance = Vector2.Distance(scaledBeginPosition, scaledEndPosition);
                var dragSpeed = distance / Duration;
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

        /// <inheritdoc/>
        public void CopyFrom(IParallelReplayableAction endAction)
        {
            if (endAction is not DragAction endDragAction)
            {
                throw new ArgumentException($"Must be of type {nameof(DragAction)}", nameof(endAction));
            }

            EndPosition = endDragAction.EndPosition;
            Notes = endDragAction.Notes;
            Duration = endDragAction.Duration;
        }
    }
}
