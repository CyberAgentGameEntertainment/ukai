// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ukai.Components
{
    /// <summary>
    /// A component that captures click operations.
    /// Click with click position serialized as a <see cref="ClickAction"/>.
    /// </summary>
    [AddComponentMenu("Ukai/Click Capturer")]
    public class ClickCapturer : EventTrigger
    {
        [SerializeField]
        [Tooltip(
            "If true, the replay skips the captured action when its operation target is not found or cannot be operated.")]
        private bool autoSkippable;

        private MovementCapturer? _movementCapturer;

        private void Start()
        {
            _movementCapturer = FindAnyObjectByType<MovementCapturer>();
        }

        /// <inheritdoc/>
        public override void OnPointerClick(PointerEventData eventData)
        {
            var captureController = CaptureController.Instance;
            if (!captureController.IsCapturing)
            {
                return;
            }

            if (_movementCapturer)
            {
                _movementCapturer.CapturePosition();
                // Note: Capture position before clicking if a MovementCapturer component exists in the scene.
            }

            var clickAction = TryGetComponent<Button>(out var button)
                ? new ClickAction(button, eventData.position)
                : new ClickAction(gameObject, eventData.position);
            clickAction.AutoSkippable = autoSkippable;
            captureController.CaptureActionAsync(clickAction).Forget();

            base.OnPointerClick(eventData);
        }
    }
}
