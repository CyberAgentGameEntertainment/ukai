// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using UnityEngine;

namespace Ukai.UI.Common
{
    /// <summary>
    /// Pure, Canvas-free arithmetic for the recycled-window <see cref="ListView"/>: content height,
    /// row positions, the visible index range for a scroll offset, and per-row label geometry.
    /// </summary>
    internal static class ListViewLayout
    {
        /// <summary>
        /// PaddingTop + count*RowHeight + (count-1)*RowSpacing + PaddingBottom; padding-only when
        /// <paramref name="itemCount"/> &lt;= 0.
        /// </summary>
        internal static float MeasureContentHeight(int itemCount, ListViewMetrics metrics)
        {
            var verticalPadding = metrics.PaddingTop + metrics.PaddingBottom;
            if (itemCount <= 0)
            {
                return verticalPadding;
            }

            return verticalPadding + itemCount * metrics.RowHeight + (itemCount - 1) * metrics.RowSpacing;
        }

        /// <summary>
        /// Distance from the content's top edge to row <paramref name="index"/>'s top edge
        /// (PaddingTop + index * (RowHeight + RowSpacing)).
        /// </summary>
        internal static float RowTop(int index, ListViewMetrics metrics)
        {
            return metrics.PaddingTop + index * (metrics.RowHeight + metrics.RowSpacing);
        }

        /// <summary>
        /// Rows intersecting the window [scrollOffset, scrollOffset + viewportHeight) measured from the
        /// content top. Clamps negative offsets (elastic overscroll) and offsets past the end; empty for
        /// <paramref name="itemCount"/> &lt;= 0. NaN inputs clamp to 0. An offset landing in a spacing
        /// gap may include one extra edge row (harmless overscan; keeps the math simple and total).
        /// </summary>
        internal static ListViewVisibleRange VisibleRange(float scrollOffset, float viewportHeight, int itemCount,
            ListViewMetrics metrics)
        {
            if (itemCount <= 0)
            {
                // The generic clamp below would yield FirstIndex -1 here (Mathf.Clamp(0, 0, -1) == -1),
                // so the empty list needs its own exit.
                return new ListViewVisibleRange(firstIndex: 0, count: 0);
            }

            // NaN survives MathF.Max (comparisons with NaN are false), so it needs an explicit guard.
            var offset = float.IsNaN(scrollOffset) ? 0f : MathF.Max(0f, scrollOffset);
            var height = float.IsNaN(viewportHeight) ? 0f : MathF.Max(0f, viewportHeight);

            var pitch = metrics.RowHeight + metrics.RowSpacing;
            var firstIndex = Mathf.Clamp((int)MathF.Floor((offset - metrics.PaddingTop) / pitch), 0, itemCount - 1);
            var endExclusive = Mathf.Clamp((int)MathF.Ceiling((offset + height - metrics.PaddingTop) / pitch),
                0, itemCount);
            return new ListViewVisibleRange(firstIndex, Math.Max(0, endExclusive - firstIndex));
        }

        /// <summary>
        /// Label geometry for one row. <paramref name="measuredSecondaryWidth"/> &lt;= 0 (or NaN) yields
        /// SecondaryWidth 0 and PrimaryRightInset = LabelRightMargin (no dead gap); otherwise
        /// SecondaryWidth clamps to MaxSecondaryWidth and PrimaryRightInset = LabelRightMargin +
        /// SecondaryWidth + LabelGap.
        /// </summary>
        internal static ListViewLabelLayout LayoutLabels(float measuredSecondaryWidth, ListViewMetrics metrics)
        {
            // The NaN case falls into this branch naturally: NaN > 0f is false.
            if (!(measuredSecondaryWidth > 0f))
            {
                return new ListViewLabelLayout(secondaryWidth: 0f, primaryRightInset: metrics.LabelRightMargin);
            }

            var secondaryWidth = MathF.Min(measuredSecondaryWidth, metrics.MaxSecondaryWidth);
            return new ListViewLabelLayout(secondaryWidth,
                metrics.LabelRightMargin + secondaryWidth + metrics.LabelGap);
        }
    }
}
