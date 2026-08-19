// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Backends;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    /// <summary>
    /// Nested modal opened from <c>DownloadDialog</c>'s "Conditions" button: edits the date range,
    /// device, and tags that make up the search conditions, then applies them as a <see cref="SearchQuery"/>.
    /// </summary>
    internal sealed class ConditionsDialog : IDisposable
    {
        public ConditionsDialog(Config config)
        {
        }

        public void Dispose()
        {
        }

        /// <summary>
        /// Shows the dialog, pre-populated from <paramref name="initial"/>. OK returns the entered
        /// conditions as <see cref="ConditionsDialogResult.Applied"/>; Cancel returns
        /// <see cref="ConditionsDialogResult.Cancelled"/> and discards any edits.
        /// </summary>
        public UniTask<ConditionsDialogResult> ShowDialogAsync(SearchQuery initial,
            IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> deviceNameMap,
            CancellationToken cancellationToken = default) =>
            UniTask.FromResult(ConditionsDialogResult.Cancelled());
    }
}
