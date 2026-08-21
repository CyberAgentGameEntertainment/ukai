// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine;

namespace Ukai.Components
{
    /// <summary>
    /// A component that enables capture player-character movement through a 2D/3D field.
    /// The character positions is serialized as a <see cref="MoveAction"/>.
    /// </summary>
    [AddComponentMenu("Ukai/Movement Capturer")]
    public class MovementCapturer : MonoBehaviour
    {
        [Tooltip("Capture interval in seconds.")]
        [field: SerializeField]
        public uint CaptureIntervalSeconds { get; set; } = 5;

        [Tooltip("Threshold distance to consider as moved.")]
        [field: SerializeField]
        public float MovedThreshold { get; set; } = 0.1f;

        private CaptureController _captureController = null!;
        private MoveAction _moveAction;

        internal Vector3 _lastCapturedPosition; // Note: last captured or startup position
        internal float _endCaptureTime;

        private bool IsMoving =>
            Vector3.Distance(_lastCapturedPosition, gameObject.transform.position) > MovedThreshold;

        private void OnEnable()
        {
            _moveAction = default;
            _lastCapturedPosition = gameObject.transform.position;
        }

        private void Start()
        {
            _captureController = CaptureController.Instance;
        }

        private void Update()
        {
            if (_moveAction.ActionPhase == ParallelActionPhase.NotInitialized && IsMoving)
            {
                StartCapture();
            }

            if (_moveAction.ActionPhase == ParallelActionPhase.Start && Time.unscaledTime > _endCaptureTime)
            {
                EndCapture();
            }
        }

        private void StartCapture()
        {
            if (_captureController.IsCapturing)
            {
                _moveAction = new MoveAction(gameObject);
                _captureController.CaptureActionAsync(_moveAction, false).Forget();
                _endCaptureTime = Time.unscaledTime + CaptureIntervalSeconds;
            }
            else
            {
                _lastCapturedPosition = gameObject.transform.position; // update position
            }
        }

        private void EndCapture()
        {
            if (!_captureController.IsCapturing)
            {
                Debug.LogWarning("CaptureController is not capturing when EndCapture is called.");
                return;
            }

            // Capture the position
            var position = gameObject.transform.position;
            _moveAction.EndAction(position);
            _captureController.CaptureActionAsync(_moveAction).Forget();

            // Reset
            _moveAction = default;
            _lastCapturedPosition = position;
        }

        private void OnDisable()
        {
            if (_moveAction.ActionPhase == ParallelActionPhase.NotInitialized)
            {
                return;
            }

            var captureController = CaptureController.Instance;
            if (!captureController.IsCapturing)
            {
                return;
            }

            _moveAction.EndAction(gameObject.transform.position);
            captureController.CaptureActionAsync(_moveAction).Forget();
        }

        /// <summary>
        /// Capture the current position of this <c>GameObject</c>.
        /// </summary>
        public void CapturePosition()
        {
            if (!_captureController.IsCapturing)
            {
                return;
            }

            if (_moveAction.ActionPhase == ParallelActionPhase.NotInitialized)
            {
                StartCapture();
            }

            EndCapture();
        }
    }
}
