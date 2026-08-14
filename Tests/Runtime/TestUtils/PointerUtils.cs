// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.TestUtils
{
    /// <summary>
    /// Utility helpers for simulating uGUI pointer input in play-mode tests.
    /// </summary>
    internal static class PointerUtils
    {
        /// <summary>
        /// Dispatches a pointer click with the given <paramref name="clickCount"/> to every
        /// <see cref="IPointerClickHandler"/> on <paramref name="target"/> (2 = double click).
        /// </summary>
        internal static void Click(GameObject target, int clickCount)
        {
            // ExecuteEvents with a pre-set clickCount, not UguiDoubleClickOperator: the standalone
            // input module counts clicks against a 0.3-second threshold that emulated pointer events
            // never satisfy, so an operator-driven double click cannot reach clickCount 2 in tests.
            var pointerEventData = new PointerEventData(EventSystem.current) { clickCount = clickCount };
            ExecuteEvents.Execute(target, pointerEventData, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>
        /// Dispatches a pointer click with the given <paramref name="clickCount"/> starting at
        /// <paramref name="target"/> and walking up to the first ancestor (including
        /// <paramref name="target"/> itself) that owns an <see cref="IPointerClickHandler"/> -- the
        /// same walk-up-from-the-raycast-hit-object routing the standalone input module performs.
        /// Use this instead of <see cref="Click"/> when <paramref name="target"/> is a leaf that may
        /// not itself own a handler: <see cref="Click"/>'s direct <c>ExecuteEvents.Execute</c> only
        /// looks at components on <paramref name="target"/> itself and silently does nothing when
        /// none implement the handler, proving nothing about hierarchy-dependent click routing.
        /// </summary>
        internal static void ClickThroughHierarchy(GameObject target, int clickCount)
        {
            var pointerEventData = new PointerEventData(EventSystem.current) { clickCount = clickCount };
            ExecuteEvents.ExecuteHierarchy(target, pointerEventData, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>
        /// Dispatches a left-button pointer-down starting at <paramref name="target"/> and walking up
        /// to the first ancestor (including <paramref name="target"/> itself) that owns an
        /// <see cref="IPointerDownHandler"/> -- see <see cref="ClickThroughHierarchy"/> for why the
        /// hierarchy walk matters here.
        /// </summary>
        internal static void PointerDownThroughHierarchy(GameObject target)
        {
            // Left set explicitly: Selectable.OnPointerDown early-returns for any other button.
            var pointerEventData = new PointerEventData(EventSystem.current)
                { button = PointerEventData.InputButton.Left };
            ExecuteEvents.ExecuteHierarchy(target, pointerEventData, ExecuteEvents.pointerDownHandler);
        }
    }
}
