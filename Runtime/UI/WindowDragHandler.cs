// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.UI
{
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    internal sealed class WindowDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        private RectTransform _rectTransform = null!;
        private Vector2 _dragOffset;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _dragOffset = (Vector2)_rectTransform.position - eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            _rectTransform.position =
                new Vector3(eventData.position.x + _dragOffset.x, eventData.position.y + _dragOffset.y, 0);
        }
    }
}
