// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Visualizers;
using TestHelper.UI;
using TestHelper.UI.Operators.Utils;
using TestHelper.UI.Strategies;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ukai.Components
{
    /// <summary>
    /// Replay player-character movement using <see cref="Components.Rabbit"/> and On-screen stick.
    /// <br/>
    /// Attach this component to an On-Screen Stick <c>GameObject</c>, it will chase the <see cref="IPointerDownHandler"/>.
    /// This component is designed for <c>UnityEngine.InputSystem.OnScreen.OnScreenStick</c> but can also be used for any type of draggable control.
    /// <c>GameObject</c> must implement <see cref="IDragHandler"/>.
    /// </summary>
    /// <seealso href="https://docs.unity3d.com/Packages/com.unity.inputsystem@1.12/manual/OnScreen.html#on-screen-sticks"/>
    [AddComponentMenu("Ukai/Movement Replayer using On-Screen Stick")]
    public class OnScreenStickMovementReplayer : MovementReplayer
    {
        /// <summary>
        /// The distance from the on-screen control's center of origin, around which the control can move.
        /// </summary>
        [field: SerializeField]
        public float MovementRange { get; set; } = 50.0f;

        /// <summary>
        /// Stop within this distance from the target position.
        /// </summary>
        [field: SerializeField]
        public float StoppingDistance { get; set; } = 0.5f;

        /// <summary>
        /// Movement closer than this distance slows down.
        /// </summary>
        [field: SerializeField]
        public float SlowdownDistance { get; set; } = 2.0f;

        /// <summary>
        /// Maximum <see cref="Rabbit"/> movement speed.
        /// Speed is calculated from the distance and duration. This value caps the calculated speed.
        /// <br/>
        /// Note: Minimum speed is the original <see cref="NavMeshAgent.speed"/>.
        /// </summary>
        [field: SerializeField]
        public float RabbitMaxSpeed { get; set; } = 10.0f;

        /// <summary>
        /// Interval to detect if <c>movingObject</c> is stuck.
        /// </summary>
        [field: SerializeField]
        public float StuckDetectionInterval { get; set; } = 1.0f;

        /// <summary>
        /// Moving distance threshold to detect if <c>movingObject</c> is stuck.
        /// If <c>movingObject</c> does not move this distance within the <see cref="StuckDetectionInterval"/>, it is considered stuck.
        /// </summary>
        [field: SerializeField]
        public float StuckDetermineDistance { get; set; } = 0.1f;

        /// <summary>
        /// Reference <see cref="NavMeshAgent"/> copy settings to <see cref="Rabbit"/>.
        /// If omitted, use attached <see cref="NavMeshAgent"/> on the <c>movingObject</c>.
        /// If not attached, use default settings.
        /// </summary>
        public NavMeshAgent? ReferenceNavMeshAgent { get; set; }

        /// <summary>
        /// <see cref="UnityEngine.Camera"/> used to determine on-screen stick drag direction.
        /// if omitted, <see cref="UnityEngine.Camera.main"/> will be used.
        /// </summary>
        [field: SerializeField]
        public Camera? Camera { get; set; }

        /// <summary>
        /// Function used to get the center of the on-screen stick.
        /// </summary>
        public Func<GameObject, Vector2> GetScreenPoint { get; set; } = DefaultScreenPointStrategy.GetScreenPoint;

        // ReSharper disable once InconsistentNaming
        internal Rabbit? _rabbit;

        private int _dragSpeed;

        /// <inheritdoc/>
        /// <remarks>
        /// The <c>timeout</c> is used for both the <see cref="GameObjectFinder"/>'s timeout and the <see cref="NavMeshAgent"/>'s movement timeout,
        /// so it may wait up to twice the specified value.
        /// <br/>
        /// Required:
        /// <list type="bullet">
        ///   <item><c>movingObject</c> must be present in the scene and have a <see cref="NavMeshAgent"/> component attached to it.</item>
        ///   <item><see cref="OnScreenStickMovementReplayer"/> to be present in the scene.</item>
        /// </list>
        /// Overview:
        /// <list type="number">
        ///   <item>Create or find a <see cref="Components.Rabbit"/> instance to control the movement.</item>
        ///   <item>Set a <c>Rabbit</c> to the <see cref="OnScreenStickMovementReplayer"/> in the scene.</item>
        /// </list>
        /// </remarks>
        public override async UniTask MoveToAsync(GameObject? movingObject, Vector3 destination, float duration,
            ILogger? verboseLogger = null, IMovementVisualizer? visualizer = null,
            CancellationToken cancellationToken = default)
        {
            if (movingObject == null)
            {
                throw new ArgumentNullException(nameof(movingObject),
                    $"{nameof(OnScreenStickMovementReplayer)} requires a non-null movingObject.");
            }

            if (Camera == null)
            {
                Camera = Camera.main;
            }

            if (_rabbit == null)
            {
                GetOrCreateRabbit(movingObject, visualizer);
            }

            var canvasScaler = GetComponentInParent<CanvasScaler>();
            var scaleFactor = canvasScaler ? canvasScaler.scaleFactor : 1.0f;
            var fps = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60;
            _dragSpeed = (int)(MovementRange * scaleFactor * fps);

            verboseLogger?.Log(
                $"{movingObject.name} move from {movingObject.transform.position.ToString()} to {destination.ToString()}");

            try
            {
                RunRabbitAsync(movingObject, destination, duration, verboseLogger, visualizer, cancellationToken)
                    .Forget();
                // Note: not awaiting here to run in parallel

                await ChasingRabbitAsync(movingObject, destination, verboseLogger, cancellationToken);
            }
            finally
            {
                if (this != null &&　movingObject != null)
                {
                    var factor = cancellationToken.IsCancellationRequested ? "canceled" : "completed";
                    verboseLogger?.Log(
                        $"{movingObject.name} move {factor} at {movingObject.transform.position.ToString()}");
                }
            }
        }

        private void GetOrCreateRabbit(GameObject movingObject, IMovementVisualizer? visualizer)
        {
            _rabbit = FindAnyObjectByType<Rabbit>();
            if (_rabbit != null)
            {
                _rabbit.MaxSpeed = RabbitMaxSpeed;
                return;
            }

            _rabbit = new GameObject("Rabbit").AddComponent<Rabbit>();
            _rabbit.MaxSpeed = RabbitMaxSpeed;
            if (ReferenceNavMeshAgent != null)
            {
                _rabbit.InitializeWithNavMeshAgent(ReferenceNavMeshAgent);
            }
            else if (movingObject.TryGetComponent<NavMeshAgent>(out var navMeshAgent))
            {
                _rabbit.InitializeWithNavMeshAgent(navMeshAgent);
            }

            visualizer?.VisualizeRabbit(_rabbit.transform);
        }

        private async UniTask RunRabbitAsync(GameObject movingObject, Vector3 destination, float duration,
            ILogger? verboseLogger, IMovementVisualizer? visualizer, CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (this == null || movingObject == null || _rabbit == null)
                {
                    verboseLogger?.Log(LogType.Warning,
                        $"{nameof(OnScreenStickMovementReplayer)} has been destroyed during RunRabbit");
                    break;
                }

                using var rabbitCts = new CancellationTokenSource();
                _rabbit.ResetPosition(movingObject, destination);
                _rabbit.MoveToAsync(null, destination, duration, verboseLogger, visualizer, rabbitCts.Token)
                    .Forget(); // Note: not awaiting here to run in parallel

                try
                {
                    // ReSharper disable once PossiblyMistakenUseOfCancellationToken
                    await DetectStuckAsync(movingObject, verboseLogger, cancellationToken);
                }
                finally
                {
                    rabbitCts.Cancel();
                }
            }
        }

        private async UniTask DetectStuckAsync(GameObject movingObject, ILogger? verboseLogger,
            CancellationToken cancellationToken)
        {
            var lastPosition = movingObject.transform.position;

            while (!cancellationToken.IsCancellationRequested)
            {
                // THP4001 (do not use scaled time) does not fit: scaled time is deliberate so that
                // stuck detection does not fire while the game is paused (timeScale 0), when the
                // moving object legitimately stands still.
#pragma warning disable THP4001
                await UniTask.Delay(TimeSpan.FromSeconds(StuckDetectionInterval), cancellationToken: cancellationToken);
#pragma warning restore THP4001

                if (this == null || movingObject == null)
                {
                    verboseLogger?.Log(LogType.Warning,
                        $"{nameof(OnScreenStickMovementReplayer)} has been destroyed during DetectStuck");
                    break;
                }

                var currentPosition = movingObject.transform.position;
                var delta = Vector3.Distance(lastPosition, currentPosition);
                if (delta < StuckDetermineDistance)
                {
                    verboseLogger?.Log(LogType.Warning,
                        $"{movingObject.name} is considered stuck at {currentPosition.ToString()}, respawn Rabbit");
                    break;
                }

                lastPosition = currentPosition;
            }
        }

        private async UniTask ChasingRabbitAsync(GameObject? movingObject, Vector3 destination, ILogger? verboseLogger,
            CancellationToken cancellationToken)
        {
            var dragOrigin = GetScreenPoint.Invoke(gameObject);
            var raycastResult = new RaycastResult { screenPosition = dragOrigin };
            using var dragSimulator = new PointerDragEventSimulator(gameObject, raycastResult, verboseLogger);
            dragSimulator.BeginDrag();

            while (!cancellationToken.IsCancellationRequested)
            {
                if (this == null || gameObject == null || movingObject == null || _rabbit == null)
                {
                    verboseLogger?.Log(LogType.Warning,
                        $"{nameof(OnScreenStickMovementReplayer)} has been destroyed during MoveToAsync");
                    break;
                }

                var remainingDistance = Distance(movingObject.transform.position, destination);
                if (remainingDistance <= StoppingDistance)
                {
                    break;
                }

                var distanceToRabbit = Distance(movingObject.transform.position, _rabbit.transform.position);
                var dragFactor = distanceToRabbit < SlowdownDistance ? distanceToRabbit / SlowdownDistance : 1.0f;
                var axis = CalcAxis(movingObject) * (MovementRange * dragFactor);
                var dragDestination = dragOrigin + axis;

                await dragSimulator.DragAsync(dragDestination, _dragSpeed, null, cancellationToken);
            }

            dragSimulator.EndDrag(out _, out _);
        }

        private static float Distance(Vector3 src, Vector3 dst)
        {
            return Vector3.Distance(new Vector2(src.x, src.z), new Vector2(dst.x, dst.z));
        }

        internal Vector2 CalcAxis(GameObject movingObject)
        {
            var direction = _rabbit!.transform.position - movingObject.transform.position;
            var localDirection = Camera!.transform.InverseTransformDirection(direction);
            return new Vector2(localDirection.x, localDirection.z).normalized;
        }
    }
}
