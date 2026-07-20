// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Ukai.UI
{
    /// <summary>
    /// Fetches the device name map, searches the backend, and downloads the selected capture data.
    /// </summary>
    internal sealed class DownloadDialog : IDisposable
    {
        public DownloadDialog(Config config)
        {
        }

        public void Dispose()
        {
        }

        public UniTask<DownloadDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default) =>
            UniTask.FromResult(default(DownloadDialogResult));
    }
}
