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
    }
}
