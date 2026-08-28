// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Internals;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    /// <summary>
    /// Single-button acknowledge-only modal shown when a backend operation fails, so the
    /// failure is visible to the user instead of only appearing in the console log.
    /// </summary>
    internal sealed class ErrorDialog : IDisposable
    {
        private readonly GameObject _dialogRoot;
        private readonly Text? _messageText;
        private readonly Button _okButton = null!;

        public ErrorDialog(Config config)
        {
            var canvas = UkaiCanvas.GetInstance(config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ErrorDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            foreach (var text in ComponentSearchBuffer<Text>.GetComponentsInChildren(_dialogRoot))
            {
                if (text.name == "Message")
                {
                    _messageText = text;
                }
            }

            foreach (var button in ComponentSearchBuffer<Button>.GetComponentsInChildren(_dialogRoot))
            {
                switch (button.name)
                {
                    case "OkButton":
                        _okButton = button;
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }
        }

        public void Dispose()
        {
            if (_dialogRoot == null) return;
            Object.Destroy(_dialogRoot);
        }

        public async UniTask ShowDialogAsync(string message, CancellationToken cancellationToken = default)
        {
            if (_messageText != null)
            {
                _messageText.text = message;
            }

            var completionSource = new UniTaskCompletionSource();

            _okButton.onClick.RemoveAllListeners();
            _okButton.onClick.AddListener(() => completionSource.TrySetResult());

            using (cancellationToken.Register(() => completionSource.TrySetCanceled(cancellationToken)))
            {
                _dialogRoot.SetActive(true);
                try
                {
                    await completionSource.Task;
                }
                finally
                {
                    _dialogRoot.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Shows the error dialog for an exception caught in a backend-operation catch block.
        /// </summary>
        /// <remarks>
        /// Switches to the main thread first: <c>IBackend</c> is a public extensibility point, and an
        /// external implementation's transport is not guaranteed to resume on the main thread before
        /// throwing (e.g. after its own thread-pool work). Constructing/showing a dialog off the main
        /// thread would throw, and the test double used to fake <c>IBackend</c> always completes on
        /// the main thread, so omitting this switch would pass every test while breaking with some
        /// real backends.
        /// </remarks>
        internal static async UniTask ShowAsync(Config config, string operationDescription, Exception exception,
            CancellationToken cancellationToken = default)
        {
            await UniTask.SwitchToMainThread();

            using var dialog = new ErrorDialog(config);
            await dialog.ShowDialogAsync(operationDescription + "\n" + exception.Message, cancellationToken);
        }
    }
}
