// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ukai.UI
{
    /// <summary>
    /// Single-button acknowledge-only modal shown when a backend operation fails, so the
    /// failure is visible to the user instead of only appearing in the console log.
    /// </summary>
    internal sealed class ErrorDialog : IDisposable
    {
        private readonly GameObject _dialogRoot = null!;
        private readonly Text? _messageText;
        private readonly Button _okButton = null!;

        public ErrorDialog(Config config)
        {
        }

        public void Dispose()
        {
        }

        public UniTask ShowDialogAsync(string message, CancellationToken cancellationToken = default)
        {
            return default;
        }

        /// <summary>
        /// Shows the error dialog for an exception caught in a backend-operation catch block.
        /// </summary>
        internal static UniTask ShowAsync(Config config, string operationDescription, Exception exception,
            CancellationToken cancellationToken = default)
        {
            return default;
        }
    }
}
