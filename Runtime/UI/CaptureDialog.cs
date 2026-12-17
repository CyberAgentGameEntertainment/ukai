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
    internal sealed class CaptureDialog : IDisposable
    {
        private const string PlayerPrefsKeyPrefix = "ukai.ui.capturedialog.";
        private const string PlayerPrefsKeyScreenshotScale = PlayerPrefsKeyPrefix + "screenshot-scale-percent";

        private const string PlayerPrefsKeyHideCapturingWindowInScreenshot =
            PlayerPrefsKeyPrefix + "hide-capturing-window-in-screenshot";

        private readonly GameObject _dialogRoot;
        private readonly InputField _screenshotScaleInputField;
        private readonly Toggle _hideCapturingWindowInScreenshotToggle;
        private readonly Button _closeButton;
        private readonly Button _startButton;

        private readonly Config _config;

        public CaptureDialog(Config config)
        {
            _config = config;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/CaptureDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            var view = _dialogRoot.GetComponent<CaptureDialogView>();
            _screenshotScaleInputField = view.ScreenshotScaleInputField;
            _screenshotScaleInputField.text =
                PlayerPrefs.GetInt(PlayerPrefsKeyScreenshotScale, _config.ScreenshotScalePercent).ToString();
            _hideCapturingWindowInScreenshotToggle = view.HideCapturingWindowInScreenshotToggle;
            _hideCapturingWindowInScreenshotToggle.isOn = PlayerPrefs.GetInt(
                PlayerPrefsKeyHideCapturingWindowInScreenshot,
                _config.HideCapturingWindowInScreenshot ? 1 : 0) != 0;
            _closeButton = view.CloseButton;
            _startButton = view.StartButton;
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

                _config.HideCapturingWindowInScreenshot = _hideCapturingWindowInScreenshotToggle.isOn;

                PlayerPrefs.SetInt(PlayerPrefsKeyScreenshotScale, _config.ScreenshotScalePercent);
                PlayerPrefs.SetInt(PlayerPrefsKeyHideCapturingWindowInScreenshot,
                    _config.HideCapturingWindowInScreenshot ? 1 : 0);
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
            PlayerPrefs.DeleteKey(PlayerPrefsKeyHideCapturingWindowInScreenshot);
            // PlayerPrefs.Save (banned as RS0030) is allowed here: an explicit reset entry point,
            // not the player loop.
#pragma warning disable RS0030
            PlayerPrefs.Save();
#pragma warning restore RS0030
        }
    }
}
