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
        private DragAction? _dragAction;

        /// <inheritdoc/>
        public override void OnBeginDrag(PointerEventData eventData)
        {
            var captureController = CaptureController.Instance;
            if (captureController.IsCapturing)
            {
                _dragAction = new DragAction(eventData.pointerDrag, eventData.position);
                captureController.CaptureActionAsync(_dragAction, false).Forget();
            }

            Debug.Log("OnBeginDrag: " + eventData.position);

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

            Debug.Log("OnEndDrag: " + eventData.position);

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
