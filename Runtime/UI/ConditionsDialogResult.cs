// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Ukai.Backends;

namespace Ukai.UI
{
    /// <summary>
    /// Result of <see cref="ConditionsDialog.ShowDialogAsync"/>.
    /// </summary>
    internal readonly struct ConditionsDialogResult
    {
        /// <summary>True when the conditions were applied.</summary>
        internal bool IsApplied { get; }

        /// <summary>The applied conditions. Non-null exactly when <see cref="IsApplied"/> is true.</summary>
        internal SearchQuery? Conditions { get; }

        private ConditionsDialogResult(bool isApplied, SearchQuery? conditions)
        {
            IsApplied = isApplied;
            Conditions = conditions;
        }

        internal static ConditionsDialogResult Cancelled() => new(false, null);

        internal static ConditionsDialogResult Applied(SearchQuery conditions) => new(true, conditions);
    }
}
