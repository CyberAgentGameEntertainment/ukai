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
    public partial class MoveAction : ParallelReplayableAction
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
        [YamlIgnore] // Not serialized.
        public override DelayType DelayType => DelayType.DelayBeforeAction;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override bool IgnoreClipping => false;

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
            string? screenshot, uint actionId, ParallelActionPhase actionPhase, float duration)
        {
            MovingObject = movingObject;
            Position = position;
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
        public MoveAction(GameObject moveTarget)
        {
            MovingObject = new ReplayableObject(moveTarget);
            Position = default; // Set in CreateEndAction method.
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
            ActionPhase = ParallelActionPhase.Start;
            Duration = 0f; // Set in CreateEndAction method.
        }

        /// <summary>
        /// Set end move state.
        /// </summary>
        /// <param name="endPosition">End object position in the world space.</param>
        [Obsolete("Use CreateEndAction(Vector3) instead. This overwrites the action, which may still be waiting to be captured.")]
        public void EndAction(Vector3 endPosition)
        {
            Position = endPosition;
            ActionPhase = ParallelActionPhase.End;
            Duration = Time.unscaledTime - UnscaledTime;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
        }

        /// <summary>
        /// Not supported because the end move action needs the end position.
        /// Use <see cref="CreateEndAction(Vector3)"/> instead.
        /// </summary>
        /// <exception cref="InvalidOperationException">Always thrown.</exception>
        public override ParallelReplayableAction CreateEndAction() =>
            throw new InvalidOperationException($"Use {nameof(CreateEndAction)}({nameof(Vector3)}) instead.");

        /// <summary>
        /// Create the end move action of this action, leaving this action unchanged.
        /// </summary>
        /// <param name="endPosition">End object position in the world space.</param>
        /// <returns>A new action in the <c>End</c> phase with the same <see cref="ParallelReplayableAction.ActionId"/></returns>
        /// <seealso cref="ParallelReplayableAction.CreateEndAction"/>
        public MoveAction CreateEndAction(Vector3 endPosition)
        {
            var endAction = (MoveAction)base.CreateEndAction();
            endAction.Position = endPosition;
            return endAction;
        }

        /// <inheritdoc/>
        public override async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            try
            {
                if (PairedAction is not MoveAction endAction)
                {
                    throw new InvalidOperationException(
                        $"Must be paired with an End entry of type {nameof(MoveAction)}, but was {PairedAction?.GetType().Name ?? "null"}.");
                }

                var matcher = new ComponentMatcher(name: MovingObject.Name, path: MovingObject.Path);
                var finder = controller.Finder;
                var finderResult = await finder.FindByMatcherAsync(matcher, reachable: false, interactable: false,
                    cancellationToken: cancellationToken);
                var gameObject = finderResult.GameObject;

                finderResult = await finder.FindByMatcherAsync(new MovementReplayerMatcher(),
                    reachable: false, interactable: false, cancellationToken: cancellationToken);
                var replayer = finderResult.GameObject.GetComponent<MovementReplayer>();

                controller.Logger.Log($"Move to {endAction.Position.ToString()} using {replayer.GetType().Name}.");
                await replayer.MoveToAsync(gameObject, endAction.Position, endAction.Duration, controller.VerboseLogger,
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
    }
}
