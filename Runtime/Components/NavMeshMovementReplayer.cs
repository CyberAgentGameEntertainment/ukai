// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Visualizers;
using UnityEngine;
using UnityEngine.AI;

namespace Ukai.Components
{
    /// <summary>
    /// Replay player-character movement using <see cref="NavMeshAgent"/>.
    /// Attach this component to a player-character <c>GameObject</c>.
    /// </summary>
    /// <remarks>
    /// Overwrites the <see cref="NavMeshAgent.speed"/> during movement, and restores it afterward.
    /// </remarks>
    [AddComponentMenu("Ukai/Movement Replayer using NavMeshAgent")]
    [RequireComponent(typeof(NavMeshAgent))]
    public class NavMeshMovementReplayer : MovementReplayer
    {
        /// <summary>
        /// A tolerance added to <see cref="NavMeshAgent.stoppingDistance"/> to determine when to stop.
        /// Use if the scene scale is small.
        /// </summary>
        [field: SerializeField]
        public float StoppingDistanceTolerance { get; set; }

        /// <summary>
        /// Maximum movement speed.
        /// Speed is calculated from the distance and duration. This value caps the calculated speed.
        /// <br/>
        /// Note: Minimum speed is the original <see cref="NavMeshAgent.speed"/>.
        /// </summary>
        [field: SerializeField]
        public float MaxSpeed { get; set; } = 10.0f;

        /// <inheritdoc/>
        /// <remarks>
        /// <c>movingObject</c> is not used. Uses the <c>GameObject</c> that this component is attached to.
        /// </remarks>
        public override async Awaitable MoveToAsync(GameObject? movingObject, Vector3 destination, float duration,
            ILogger? verboseLogger = null, IMovementVisualizer? visualizer = null,
            CancellationToken cancellationToken = default)
        {
            if (!gameObject.TryGetComponent<NavMeshAgent>(out var navMeshAgent))
            {
                throw new MissingComponentException(
                    $"{gameObject.name} does not have a NavMeshAgent component. Cannot replay MoveAction.");
            }

            if (!navMeshAgent.SetDestination(destination))
            {
                throw new ArgumentException(
                    $"Destination request failed. src: {gameObject.transform.position.ToString()}, dest: {destination.ToString()}");
            }

            await UniTask.WaitUntil(() => !navMeshAgent.pathPending, cancellationToken: cancellationToken);
            if (navMeshAgent.pathStatus != NavMeshPathStatus.PathComplete)
            {
                throw new ArgumentException(
                    $"Path calculation failed. src: {gameObject.transform.position.ToString()}, dest: {destination.ToString()}");
            }

            verboseLogger?.Log(
                $"{gameObject.name} move from {transform.position.ToString()} to {destination.ToString()}");
            visualizer?.VisualizeDestinationAndPath(navMeshAgent);

            var backupSpeed = navMeshAgent.speed;
            try
            {
                navMeshAgent.speed = CalcSpeed(navMeshAgent, duration);
                await WaitUntilArrivedAsync(navMeshAgent, verboseLogger, cancellationToken);
            }
            finally
            {
                if (this != null &&　navMeshAgent != null)
                {
                    navMeshAgent.speed = backupSpeed;
                }

                if (this != null &&　gameObject != null)
                {
                    var factor = cancellationToken.IsCancellationRequested ? "canceled" : "completed";
                    verboseLogger?.Log($"{gameObject.name} move {factor} at {transform.position.ToString()}");
                }
            }
        }

        private async UniTask WaitUntilArrivedAsync(NavMeshAgent navMeshAgent, ILogger? verboseLogger,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (this == null || gameObject == null || navMeshAgent == null)
                {
                    verboseLogger?.Log(LogType.Warning,
                        $"{nameof(NavMeshMovementReplayer)} has been destroyed during MoveToAsync");
                    break;
                }

                if (navMeshAgent.remainingDistance <= navMeshAgent.stoppingDistance + StoppingDistanceTolerance)
                {
                    break;
                }

                await UniTask.NextFrame(cancellationToken);
            }
        }

        private float CalcSpeed(NavMeshAgent navMeshAgent, float duration)
        {
            var speed = navMeshAgent.remainingDistance / (duration > 1f ? duration : 1f);
            if (speed < navMeshAgent.speed)
            {
                speed = navMeshAgent.speed;
            }

            if (speed > MaxSpeed)
            {
                speed = MaxSpeed;
            }

            return speed;
        }
    }
}
