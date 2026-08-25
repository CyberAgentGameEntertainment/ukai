// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.UI.Common
{
    /// <summary>
    /// Scalars describing the authored <see cref="ListView"/> geometry: content padding, row pitch,
    /// label insets, and the maximum secondary-label width. Kept as data so the layout arithmetic in
    /// <see cref="ListViewLayout"/> stays a pure function of these values.
    /// </summary>
    internal readonly struct ListViewMetrics
    {
        internal float PaddingLeft { get; }
        internal float PaddingRight { get; }
        internal float PaddingTop { get; }
        internal float PaddingBottom { get; }
        internal float RowHeight { get; }
        internal float RowSpacing { get; }
        internal float PrimaryLeftInset { get; }
        internal float LabelGap { get; }
        internal float LabelRightMargin { get; }
        internal float MaxSecondaryWidth { get; }

        internal ListViewMetrics(float paddingLeft, float paddingRight, float paddingTop, float paddingBottom,
            float rowHeight, float rowSpacing, float primaryLeftInset, float labelGap, float labelRightMargin,
            float maxSecondaryWidth)
        {
            PaddingLeft = paddingLeft;
            PaddingRight = paddingRight;
            PaddingTop = paddingTop;
            PaddingBottom = paddingBottom;
            RowHeight = rowHeight;
            RowSpacing = rowSpacing;
            PrimaryLeftInset = primaryLeftInset;
            LabelGap = labelGap;
            LabelRightMargin = labelRightMargin;
            MaxSecondaryWidth = maxSecondaryWidth;
        }

        /// <summary>
        /// The metrics matching ListViewCell.prefab's authored geometry. The padding and spacing were
        /// formerly authored in ManageDialog.prefab's layout group; since rows became code-positioned,
        /// they exist only here.
        /// </summary>
        internal static ListViewMetrics Default { get; } = new(paddingLeft: 16f, paddingRight: 16f, paddingTop: 16f,
            paddingBottom: 16f, rowHeight: 40f, rowSpacing: 8f, primaryLeftInset: 40f, labelGap: 4f,
            labelRightMargin: 4f, maxSecondaryWidth: 168f);
    }
}
