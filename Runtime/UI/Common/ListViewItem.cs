// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.UI.Common
{
    /// <summary>
    /// One row of a <see cref="ListView"/>.
    /// </summary>
    internal readonly struct ListViewItem
    {
        /// <summary>
        /// GameObject name given to the instantiated row. Must be unique within the list so
        /// automated tests can find a specific row by name.
        /// </summary>
        public string RowName { get; }

        /// <summary>
        /// Main label, shown at the left of the row (may truncate).
        /// </summary>
        public string PrimaryText { get; }

        /// <summary>
        /// Sub label, right-aligned at the right edge of the row.
        /// </summary>
        public string SecondaryText { get; }

        public ListViewItem(string rowName, string primaryText, string secondaryText)
        {
            RowName = rowName;
            PrimaryText = primaryText;
            SecondaryText = secondaryText;
        }
    }
}
