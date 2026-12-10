// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.TestDoubles
{
    // A click receiver that is not a Selectable.
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class FakePointerClickHandler : MonoBehaviour, IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData eventData)
        {
        }
    }
}
