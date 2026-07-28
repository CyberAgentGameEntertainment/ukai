// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    /// <summary>
    /// Modal for adding a tag: free text entry or picking from the shared candidate vocabulary,
    /// incrementally filtered. Reused by <c>MetadataDialog</c> and <c>DownloadDialog</c>.
    /// </summary>
    internal sealed class AddTagDialog : IDisposable
    {
        public AddTagDialog(Config config)
        {
        }

        /// <summary>
        /// Shows the dialog. <paramref name="assignedTags"/> drives both candidate exclusion and the
        /// <c>[Add]</c> interactable rule.
        /// </summary>
        public UniTask<AddTagDialogResult> ShowDialogAsync(IReadOnlyCollection<string> assignedTags,
            CancellationToken cancellationToken = default) =>
            UniTask.FromResult(AddTagDialogResult.Cancelled());

        public void Dispose()
        {
        }
    }
}
