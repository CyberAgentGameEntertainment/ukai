// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.TestDoubles
{
    // A click receiver that is also the Down receiver and the drag receiver.
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class FakePointerClickDownDragHandler : MonoBehaviour, IPointerClickHandler, IPointerDownHandler,
        IDragHandler
    {
        public void OnPointerClick(PointerEventData eventData)
        {
        }

        public void OnPointerDown(PointerEventData eventData)
        {
        }

        public void OnDrag(PointerEventData eventData)
        {
        }
    }
}
