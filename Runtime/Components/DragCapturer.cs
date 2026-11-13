// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.Components
{
    /// <summary>
    /// A component that captures drag operations.
    /// Dragging start and end positions serialized as a <see cref="DragAction"/>.
    /// </summary>
    [AddComponentMenu("Ukai/Drag Capturer")]
    public class DragCapturer : EventTrigger
    {
        [SerializeField]
        [Tooltip(
            "If true, the replay skips the captured action when its operation target is not found or cannot be operated.")]
        private bool autoSkippable;

        private DragAction? _dragAction;

        /// <inheritdoc/>
        public override void OnBeginDrag(PointerEventData eventData)
        {
            var captureController = CaptureController.Instance;
            if (captureController.IsCapturing)
            {
                _dragAction = new DragAction(eventData.pointerDrag, eventData.position)
                {
                    AutoSkippable = autoSkippable
                };
                captureController.CaptureActionAsync(_dragAction, false).Forget();
            }

            base.OnBeginDrag(eventData);
        }

        /// <inheritdoc/>
        public override void OnEndDrag(PointerEventData eventData)
        {
            var captureController = CaptureController.Instance;
            if (captureController.IsCapturing && _dragAction != null)
            {
                _dragAction = _dragAction.CreateEndAction(eventData.position);
                captureController.CaptureActionAsync(_dragAction).Forget();
            }

            base.OnEndDrag(eventData);
        }

        private void OnDestroy()
        {
            if (_dragAction == null)
            {
                return;
            }

            var captureController = CaptureController.Instance;
            if (!captureController.IsCapturing)
            {
                return;
            }

            _dragAction = _dragAction.CreateEndAction(Vector2.zero, "Drag canceled due to destroy GameObject");
            captureController.CaptureActionAsync(_dragAction).Forget();
        }
    }
}
