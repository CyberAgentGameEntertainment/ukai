// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.UI
{
    /// <summary>
    /// Reports a double click. <c>AddComponent</c>ed at runtime alongside an existing <c>Button</c>
    /// (uGUI has no built-in double-click); the cell's <c>Button.onClick</c> handles the single-click
    /// behavior (setting the tag-name input text), this component handles the second click (confirming).
    /// </summary>
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    internal sealed class DoubleClickHandler : MonoBehaviour, IPointerClickHandler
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
    }
}
