// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.TestDoubles
{
    // A click receiver that is also the drag receiver, with no IPointerDownHandler of its own.
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class FakePointerClickDragHandler : MonoBehaviour, IPointerClickHandler, IDragHandler
    {
        public void OnPointerClick(PointerEventData eventData)
        {
        }

        public void OnDrag(PointerEventData eventData)
        {
        }
    }
}
