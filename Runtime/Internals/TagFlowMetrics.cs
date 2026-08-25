// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.Internals
{
    /// <summary>
    /// Layout scalars for <see cref="Ukai.UI.Common.TagFlow"/> row-wrapping (<see cref="TagFlowLayout"/>).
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

        /// <summary>
        /// Rows visible before the host's scroll viewport caps growth (<see cref="int.MaxValue"/> means
        /// unbounded -- the pre-viewport behavior, kept as the default so callers that construct their own
        /// metrics without naming this parameter are unaffected).
        /// </summary>
        internal int MaxVisibleRows { get; }

        internal TagFlowMetrics(float rowWidth, float itemSpacing, float rowHeight, float rowSpacing,
            int maxVisibleRows = int.MaxValue)
        {
            RowWidth = rowWidth;
            ItemSpacing = itemSpacing;
            RowHeight = rowHeight;
            RowSpacing = rowSpacing;
            MaxVisibleRows = maxVisibleRows;
        }

        /// <summary>The metrics authored into <c>MetadataDialog.prefab</c>/<c>DownloadDialog.prefab</c>'s TagFlow.</summary>
        internal static TagFlowMetrics Default { get; } = new(rowWidth: 544f, itemSpacing: 4f, rowHeight: 36f,
            rowSpacing: 4f, maxVisibleRows: 3);
    }
}
