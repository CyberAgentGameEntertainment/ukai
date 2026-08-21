// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.UI.Common
{
    /// <summary>
    /// Reports a double click. <c>AddComponent</c>ed at runtime alongside an existing
    /// <c>Selectable</c> (<c>Button</c>, <c>Toggle</c>, ...) because uGUI has no built-in
    /// double-click; the host's own click handling still fires on each click, this component
    /// additionally fires on the second one. When hosted alone (no sibling <c>Selectable</c>
    /// on the same GameObject), also claims pointer-down so clicks and presses stop here
    /// instead of bubbling to an ancestor <c>Selectable</c>.
    /// </summary>
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    internal sealed class DoubleClickHandler : MonoBehaviour, IPointerClickHandler, IPointerDownHandler
    {
        /// <summary>Invoked when <see cref="PointerEventData.clickCount"/> reaches 2 or more.</summary>
        internal Action? DoubleClicked { get; set; }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.clickCount >= 2)
            {
                DoubleClicked?.Invoke();
            }
        }

        // Empty on purpose: claims the pointer-down so it stops here rather than bubbling to an
        // ancestor Selectable (e.g. a row-root Toggle), which would otherwise show a pressed
        // tint and gain EventSystem selection for a click that should do nothing.
        public void OnPointerDown(PointerEventData eventData)
        {
        }
    }
}
