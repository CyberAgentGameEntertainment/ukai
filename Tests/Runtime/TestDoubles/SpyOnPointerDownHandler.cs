// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.TestDoubles
{
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class SpyOnPointerDownHandler : MonoBehaviour, IPointerDownHandler
    {
        public int PointerDownCount { get; private set; }
        public bool WasPointerDown => PointerDownCount > 0;

        public void OnPointerDown(PointerEventData eventData) => PointerDownCount++;
    }
}
