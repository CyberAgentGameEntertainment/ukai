// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;

namespace Ukai.Internals
{
    /// <summary>
    /// Pure flow-wrapping arithmetic for <see cref="Ukai.UI.Common.TagFlow"/>. Knows nothing about
    /// <c>GameObject</c>, <c>Text</c>, or fonts.
    /// </summary>
    internal static class TagFlowLayout
    {
        /// <summary>
        /// Result[i] is the 0-based row index of item i, assigned via greedy left-to-right packing. An
        /// item joins the current row when the row is empty, or when
        /// <c>used + ItemSpacing + width &lt;= RowWidth</c>; otherwise a new row starts. An item wider
        /// than <see cref="TagFlowMetrics.RowWidth"/> is placed alone on its own row (the next item
        /// always starts a new row). Negative/NaN widths clamp to 0. Null/empty input returns an empty
        /// result.
        /// </summary>
        internal static IReadOnlyList<int> AssignRows(IReadOnlyList<float>? itemWidths, TagFlowMetrics metrics)
        {
            if (itemWidths == null || itemWidths.Count == 0)
            {
                return Array.Empty<int>();
            }

            var rows = new int[itemWidths.Count];
            var row = 0;
            var usedWidth = 0f;
            var rowHasItem = false;

            for (var i = 0; i < itemWidths.Count; i++)
            {
                var width = ClampWidth(itemWidths[i]);
                var fitsCurrentRow = !rowHasItem || usedWidth + metrics.ItemSpacing + width <= metrics.RowWidth;
                if (!fitsCurrentRow)
                {
                    row++;
                    usedWidth = 0f;
                    rowHasItem = false;
                }

                rows[i] = row;
                // An over-wide item (usedWidth > RowWidth here) needs no explicit "start a new row"
                // step for the next item: usedWidth alone already exceeds RowWidth, so the next
                // iteration's fitsCurrentRow check fails on its own regardless of that item's width.
                usedWidth = rowHasItem ? usedWidth + metrics.ItemSpacing + width : width;
                rowHasItem = true;
            }

            return rows;
        }

        /// <summary>
        /// The flow height for <paramref name="rowCount"/> rows under <paramref name="metrics"/>.
        /// Non-positive <paramref name="rowCount"/> returns 0.
        /// </summary>
        internal static float MeasureHeight(int rowCount, TagFlowMetrics metrics) =>
            rowCount <= 0 ? 0f : rowCount * metrics.RowHeight + (rowCount - 1) * metrics.RowSpacing;

        /// <summary>
        /// The number of rows represented by <paramref name="rowAssignments"/> (last element + 1, or 0
        /// when empty).
        /// </summary>
        internal static int CountRows(IReadOnlyList<int> rowAssignments) =>
            rowAssignments.Count == 0 ? 0 : rowAssignments[^1] + 1;

        private static float ClampWidth(float width) => float.IsNaN(width) || width < 0f ? 0f : width;
    }
}
