// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.Internals
{
    /// <summary>
    /// Layout scalars for <see cref="Ukai.UI.TagFlow"/> row-wrapping (<see cref="TagFlowLayout"/>).
    /// </summary>
    internal readonly struct TagFlowMetrics
    {
        /// <summary>Usable width inside the flow root (px).</summary>
        internal float RowWidth { get; }

        /// <summary>Horizontal gap between items on the same row (px).</summary>
        internal float ItemSpacing { get; }

        /// <summary>Height of one row (px).</summary>
        internal float RowHeight { get; }

        /// <summary>Vertical gap between rows (px).</summary>
        internal float RowSpacing { get; }

        internal TagFlowMetrics(float rowWidth, float itemSpacing, float rowHeight, float rowSpacing)
        {
            RowWidth = rowWidth;
            ItemSpacing = itemSpacing;
            RowHeight = rowHeight;
            RowSpacing = rowSpacing;
        }

        /// <summary>The metrics authored into <c>MetadataDialog.prefab</c>/<c>DownloadDialog.prefab</c>'s TagFlow.</summary>
        internal static TagFlowMetrics Default { get; } = new(rowWidth: 340f, itemSpacing: 4f, rowHeight: 22f,
            rowSpacing: 2f);
    }
}
