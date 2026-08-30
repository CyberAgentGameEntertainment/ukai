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

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    internal sealed class ConfirmDialog : IDisposable
    {
        private readonly GameObject _dialogRoot;
        private readonly Text _messageText;
        private readonly Button _confirmButton;
        private readonly Button _dismissButton;

        public ConfirmDialog(Config config)
        {
            var canvas = UkaiCanvas.GetInstance(config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ConfirmDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            var view = _dialogRoot.GetComponent<ConfirmDialogView>();
            _messageText = view.MessageText;
            _confirmButton = view.ConfirmButton;
            _dismissButton = view.DismissButton;
        }

        public void Dispose()
        {
            if (_dialogRoot == null) return;
            Object.Destroy(_dialogRoot);
        }

        public async UniTask<bool> ShowDialogAsync(string message, CancellationToken cancellationToken = default)
        {
            _messageText.text = message;

            var completionSource = new UniTaskCompletionSource<bool>();

            _confirmButton.onClick.RemoveAllListeners();
            _confirmButton.onClick.AddListener(() => completionSource.TrySetResult(true));

            _dismissButton.onClick.RemoveAllListeners();
            _dismissButton.onClick.AddListener(() => completionSource.TrySetResult(false));

            using (cancellationToken.Register(() => completionSource.TrySetCanceled(cancellationToken)))
            {
                _dialogRoot.SetActive(true);
                try
                {
                    return await completionSource.Task;
                }
                finally
                {
                    _dialogRoot.SetActive(false);
                }
            }
        }
    }
}
