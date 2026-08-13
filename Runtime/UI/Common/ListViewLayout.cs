// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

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
            return 0f;
        }

        /// <summary>
        /// Distance from the content's top edge to row <paramref name="index"/>'s top edge
        /// (PaddingTop + index * (RowHeight + RowSpacing)).
        /// </summary>
        internal static float RowTop(int index, ListViewMetrics metrics)
        {
            return 0f;
        }

        /// <summary>
        /// Rows intersecting the window [scrollOffset, scrollOffset + viewportHeight) measured from the
        /// content top. Clamps negative offsets (elastic overscroll) and offsets past the end; empty for
        /// <paramref name="itemCount"/> &lt;= 0. NaN inputs clamp to 0.
        /// </summary>
        internal static ListViewVisibleRange VisibleRange(float scrollOffset, float viewportHeight, int itemCount,
            ListViewMetrics metrics)
        {
            return default;
        }

        /// <summary>
        /// Label geometry for one row. <paramref name="measuredSecondaryWidth"/> &lt;= 0 (or NaN) yields
        /// SecondaryWidth 0 and PrimaryRightInset = LabelRightMargin (no dead gap); otherwise
        /// SecondaryWidth clamps to MaxSecondaryWidth and PrimaryRightInset = LabelRightMargin +
        /// SecondaryWidth + LabelGap.
        /// </summary>
        internal static ListViewLabelLayout LayoutLabels(float measuredSecondaryWidth, ListViewMetrics metrics)
        {
            return default;
        }
    }
}
