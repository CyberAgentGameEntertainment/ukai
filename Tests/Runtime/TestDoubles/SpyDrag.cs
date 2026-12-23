// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.TestDoubles
{
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class SpyDrag : MonoBehaviour, IBeginDragHandler, IEndDragHandler, IDragHandler
    {
        public float DragStartTime { get; private set; }
        public float DragEndTime { get; private set; }

        // Real seconds of every completed drag, in order.
        public List<float> DragDurations { get; } = new();

        public void OnBeginDrag(PointerEventData eventData)
        {
            DragStartTime = Time.realtimeSinceStartup;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            DragEndTime = Time.realtimeSinceStartup;
            DragDurations.Add(DragEndTime - DragStartTime);
        }

        public void OnDrag(PointerEventData eventData)
        {
            gameObject.transform.position = eventData.position;
        }
    }
}
