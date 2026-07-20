// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Ukai.UI
{
    /// <summary>
    /// Lets the user enter and register this device's display name.
    /// </summary>
    internal sealed class DeviceNameDialog : IDisposable
    {
        public DeviceNameDialog(Config config)
        {
        }

        public void Dispose()
        {
        }

        public UniTask<DeviceNameDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default) =>
            UniTask.FromResult(default(DeviceNameDialogResult));

        internal static void ClearPlayerPrefs()
        {
        }
    }
}
