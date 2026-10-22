// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Components;
using Ukai.GameObjectMatchers;
using Ukai.ReplayableActions.Objects;
using Ukai.ReplayableActions.Utils;
using TestHelper.UI.GameObjectMatchers;
using UnityEngine;
using VYaml.Annotations;
using UnityEngine.AI;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Capture and replay moving a playable character <c>GameObject</c>.
    /// <see cref="ReplayActionAsync"/> uses a <see cref="NavMeshAgent"/> attached to the character for movement.
    /// </summary>
    /// <seealso cref="NavMeshMovementReplayer"/>
    /// <seealso cref="OnScreenStickMovementReplayer"/>
    [YamlObject]
    public partial class MoveAction : IParallelReplayableAction
    {
        /// <summary>
        /// Moving target <c>GameObject</c>.
        /// </summary>
        public IReplayableObject MovingObject { get; set; }

        /// <summary>
        /// Object position in the world space.
        /// </summary>
        public Vector3 Position { get; set; }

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
        public string? IconText => null;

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
        public MoveAction()
        {
        }
#pragma warning restore CS8618

        [YamlConstructor]
        internal MoveAction(IReplayableObject movingObject, Vector3 position, int frameCount, float unscaledTime,
            string? screenshot, int actionId, ParallelActionPhase actionPhase, float duration)
        {
            MovingObject = movingObject;
            Position = position;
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
        public MoveAction(GameObject moveTarget)
        {
            MovingObject = new ReplayableObject(moveTarget);
            Position = default; // Set in EndMove method.
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
            ActionId = ParallelActionHelper.GetNextActionId();
            ActionPhase = ParallelActionPhase.Start;
            Duration = 0f; // Set in EndMove method.
            Invalid = false;
        }

        /// <summary>
        /// Set end move state.
        /// </summary>
        /// <remarks>
        /// Use <see cref="CreateEndAction"/> instead when the capture of this action is not awaited.
        /// </remarks>
        /// <param name="endPosition">End object position in the world space.</param>
        public void EndAction(Vector3 endPosition)
        {
            Position = endPosition;
            ActionPhase = ParallelActionPhase.End;
            Duration = Time.unscaledTime - UnscaledTime;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
        }

        /// <summary>
        /// Create the end move action of this action, leaving this action unchanged.
        /// </summary>
        /// <remarks>
        /// Use this instead of <see cref="EndAction"/> when the capture of this action is not awaited:
        /// <see cref="CaptureController.CaptureActionAsync(IReplayableAction,bool,System.Threading.CancellationToken)"/>
        /// can serialize this action after <see cref="EndAction"/> has already overwritten it with the end state.
        /// </remarks>
        /// <param name="endPosition">End object position in the world space.</param>
        /// <returns>A new action in the <c>End</c> phase with the same <see cref="ActionId"/></returns>
        public MoveAction CreateEndAction(Vector3 endPosition)
        {
            var endAction = (MoveAction)MemberwiseClone();
            endAction.EndAction(endPosition);
            return endAction;
        }

        /// <inheritdoc/>
        public void CancelAction()
        {
            ActionPhase = ParallelActionPhase.Cancel;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
        }

        /// <inheritdoc/>
        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var matcher = new ComponentMatcher(name: MovingObject.Name, path: MovingObject.Path);
                var finder = controller.Finder;
                var finderResult = await finder.FindByMatcherAsync(matcher, reachable: false, interactable: false,
                    cancellationToken: cancellationToken);
                var gameObject = finderResult.GameObject;

                finderResult = await finder.FindByMatcherAsync(new MovementReplayerMatcher(),
                    reachable: false, interactable: false, cancellationToken: cancellationToken);
                var replayer = finderResult.GameObject.GetComponent<MovementReplayer>();

                controller.Logger.Log($"Move to {Position.ToString()} using {replayer.GetType().Name}.");
                await replayer.MoveToAsync(gameObject, Position, Duration, controller.VerboseLogger,
                    controller.MovementVisualizer, cancellationToken);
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

        /// <inheritdoc/>
        public void CopyFrom(IParallelReplayableAction endAction)
        {
            if (endAction is not MoveAction endMoveAction)
            {
                throw new ArgumentException($"Must be of type {nameof(MoveAction)}", nameof(endAction));
            }

            Position = endMoveAction.Position;
            Duration = endMoveAction.Duration;
        }
    }
}
