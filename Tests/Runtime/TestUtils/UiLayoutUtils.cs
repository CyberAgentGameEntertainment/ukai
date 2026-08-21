// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;

namespace Ukai.TestUtils
{
    /// <summary>
    /// Utility helpers for asserting uGUI layout geometry in play-mode tests.
    /// </summary>
    internal static class UiLayoutUtils
    {
        /// <summary>
        /// Returns the axis-aligned bounding rect of <paramref name="rt"/> expressed in
        /// <paramref name="reference"/>'s local space.
        /// </summary>
        internal static Rect GetLocalRect(RectTransform rt, RectTransform reference)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            for (var i = 0; i < 4; i++)
                corners[i] = reference.InverseTransformPoint(corners[i]);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>
        /// Returns <c>true</c> when <paramref name="inner"/> fits within <paramref name="outer"/>
        /// with a 0.5-unit tolerance on each edge (compensates for sub-pixel layout rounding).
        /// </summary>
        internal static bool IsWithin(Rect inner, Rect outer) =>
            inner.xMin >= outer.xMin - 0.5f &&
            inner.xMax <= outer.xMax + 0.5f &&
            inner.yMin >= outer.yMin - 0.5f &&
            inner.yMax <= outer.yMax + 0.5f;
    }
}
