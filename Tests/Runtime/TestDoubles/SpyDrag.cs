// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.TestDoubles
{
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class SpyDrag : MonoBehaviour, IBeginDragHandler, IEndDragHandler, IDragHandler
    {
        public float DragStartTime { get; private set; }
        public float DragEndTime { get; private set; }

        public void OnBeginDrag(PointerEventData eventData)
        {
            DragStartTime = Time.realtimeSinceStartup;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            DragEndTime = Time.realtimeSinceStartup;
        }

        public void OnDrag(PointerEventData eventData)
        {
            gameObject.transform.position = eventData.position;
        }
    }
}
