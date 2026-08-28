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
    internal sealed class CaptureDialog : IDisposable
    {
        private const string PlayerPrefsKeyPrefix = "ukai.ui.capturedialog.";
        private const string PlayerPrefsKeyScreenshotScale = PlayerPrefsKeyPrefix + "screenshot-scale-percent";

        private readonly GameObject _dialogRoot;
        private readonly InputField _screenshotScaleInputField = null!;
        private readonly Button _closeButton = null!;
        private readonly Button _startButton = null!;

        private readonly Config _config;

        public CaptureDialog(Config config)
        {
            _config = config;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/CaptureDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            foreach (var inputField in ComponentSearchBuffer<InputField>.GetComponentsInChildren(_dialogRoot))
            {
                switch (inputField.name)
                {
                    case "ScreenshotScale":
                        var scale = PlayerPrefs.GetInt(PlayerPrefsKeyScreenshotScale, _config.ScreenshotScalePercent);
                        _screenshotScaleInputField = inputField;
                        _screenshotScaleInputField.text = scale.ToString();
                        break;
                    default:
                        Debug.LogError($"Unknown InputField: {inputField.name}");
                        break;
                }
            }

            foreach (var button in ComponentSearchBuffer<Button>.GetComponentsInChildren(_dialogRoot))
            {
                switch (button.name)
                {
                    case "CloseButton":
                        _closeButton = button;
                        break;
                    case "StartButton":
                        _startButton = button;
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }
        }

        public void Dispose()
        {
            if (_dialogRoot == null)
            {
                return;
            }

            Object.Destroy(_dialogRoot);
        }

        public async UniTask<CaptureDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default)
        {
            var completionSource = new UniTaskCompletionSource<CaptureDialogResult>();

            _startButton.onClick.RemoveAllListeners();
            _startButton.onClick.AddListener(() =>
            {
                if (!string.IsNullOrEmpty(_screenshotScaleInputField.text) &&
                    int.TryParse(_screenshotScaleInputField.text, out var scale))
                {
                    _config.ScreenshotScalePercent = scale;
                }

                PlayerPrefs.SetInt(PlayerPrefsKeyScreenshotScale, _config.ScreenshotScalePercent);
                // PlayerPrefs.Save (banned as RS0030) is allowed here: the Start button commit is an
                // explicit save point, not the player loop.
#pragma warning disable RS0030
                PlayerPrefs.Save();
#pragma warning restore RS0030

                completionSource.TrySetResult(CaptureDialogResult.Start);
            });

            _closeButton.onClick.RemoveAllListeners();
            _closeButton.onClick.AddListener(() =>
            {
                completionSource.TrySetResult(CaptureDialogResult.Close);
            });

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

        internal static void ClearPlayerPrefs()
        {
            PlayerPrefs.DeleteKey(PlayerPrefsKeyScreenshotScale);
            // PlayerPrefs.Save (banned as RS0030) is allowed here: an explicit reset entry point,
            // not the player loop.
#pragma warning disable RS0030
            PlayerPrefs.Save();
#pragma warning restore RS0030
        }
    }
}
