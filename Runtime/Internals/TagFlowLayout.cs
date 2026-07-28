// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;

namespace Ukai.Internals
{
    /// <summary>
    /// Pure flow-wrapping arithmetic for <see cref="Ukai.UI.TagFlow"/>. Knows nothing about
    /// <c>GameObject</c>, <c>Text</c>, or fonts.
    /// </summary>
    internal static class TagFlowLayout
    {
        /// <summary>
        /// Result[i] is the 0-based row index of item i, assigned via greedy left-to-right packing.
        /// Null/empty input returns an empty result.
        /// </summary>
        internal static IReadOnlyList<int> AssignRows(IReadOnlyList<float>? itemWidths, TagFlowMetrics metrics) =>
            Array.Empty<int>();

        /// <summary>
        /// The flow height for <paramref name="rowCount"/> rows under <paramref name="metrics"/>.
        /// Non-positive <paramref name="rowCount"/> returns 0.
        /// </summary>
        internal static float MeasureHeight(int rowCount, TagFlowMetrics metrics) => 0f;

        /// <summary>
        /// The number of rows represented by <paramref name="rowAssignments"/> (last element + 1, or 0
        /// when empty).
        /// </summary>
        internal static int CountRows(IReadOnlyList<int> rowAssignments) => 0;
    }
}
