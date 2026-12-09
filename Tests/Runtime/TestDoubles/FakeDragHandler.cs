// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.TestDoubles
{
    // A drag receiver that stays where it is while dragged.
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class FakeDragHandler : MonoBehaviour, IDragHandler
    {
        public void OnDrag(PointerEventData eventData)
        {
        }
    }
}
