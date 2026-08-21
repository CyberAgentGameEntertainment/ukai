// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.UI.Common
{
    /// <summary>
    /// Result of <see cref="ListViewLayout.LayoutLabels"/>: the secondary label's width and the
    /// primary label's right inset for one row.
    /// </summary>
    internal readonly struct ListViewLabelLayout
    {
        internal float SecondaryWidth { get; }
        internal float PrimaryRightInset { get; }

        internal ListViewLabelLayout(float secondaryWidth, float primaryRightInset)
        {
            SecondaryWidth = secondaryWidth;
            PrimaryRightInset = primaryRightInset;
        }
    }
}
