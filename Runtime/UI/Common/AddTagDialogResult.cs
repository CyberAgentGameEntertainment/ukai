// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.UI.Common
{
    /// <summary>
    /// Result of <see cref="AddTagDialog.ShowDialogAsync"/>.
    /// </summary>
    internal readonly struct AddTagDialogResult
    {
        /// <summary>True when a tag was added.</summary>
        internal bool IsAdded { get; }

        /// <summary>The added tag. Non-null exactly when <see cref="IsAdded"/> is true.</summary>
        internal string? Tag { get; }

        private AddTagDialogResult(bool isAdded, string? tag)
        {
            IsAdded = isAdded;
            Tag = tag;
        }

        internal static AddTagDialogResult Cancelled() => new(false, null);

        internal static AddTagDialogResult Added(string tag) => new(true, tag);
    }
}
