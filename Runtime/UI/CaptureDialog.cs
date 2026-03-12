// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ukai.UI
{
    internal sealed class CaptureDialog : IDisposable
    {
        private const string PlayerPrefsKeyPrefix = "ukai.ui.capturedialog.";
        internal const string PlayerPrefsKeyScreenshotScale = PlayerPrefsKeyPrefix + "screenshot-scale-percent";

        private readonly GameObject _dialogRoot;
        private readonly InputField _screenshotScaleInputField;
        private readonly Button _cancelButton;
        private readonly Button _startButton;

        private readonly CaptureConfig _config;

        public bool IsCanceled { get; private set; }

        public CaptureDialog(CaptureConfig config)
        {
            _config = config;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/CaptureDialog");
            _dialogRoot = Object.Instantiate(prefab, canvas.transform, false);

            foreach (var inputField in _dialogRoot.GetComponentsInChildren<InputField>())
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

            foreach (var button in _dialogRoot.GetComponentsInChildren<Button>())
            {
                switch (button.name)
                {
                    case "CancelButton":
                        _cancelButton = button;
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

        public async UniTask ShowDialogAsync()
        {
            var completionSource = new UniTaskCompletionSource();

            _startButton.onClick.RemoveAllListeners();
            _startButton.onClick.AddListener(() =>
            {
                if (!string.IsNullOrEmpty(_screenshotScaleInputField.text) &&
                    int.TryParse(_screenshotScaleInputField.text, out var scale))
                {
                    _config.ScreenshotScalePercent = scale;
                }

                // Save settings
                PlayerPrefs.SetFloat(PlayerPrefsKeyScreenshotScale, _config.ScreenshotScalePercent);
                PlayerPrefs.Save();

                IsCanceled = false;
                completionSource.TrySetResult();
            });

            _cancelButton.onClick.RemoveAllListeners();
            _cancelButton.onClick.AddListener(() =>
            {
                IsCanceled = true;
                completionSource.TrySetResult();
            });

            _dialogRoot.SetActive(true);
            await completionSource.Task;
            _dialogRoot.SetActive(false);
        }

        internal static void ClearPlayerPrefs()
        {
            PlayerPrefs.DeleteKey(PlayerPrefsKeyScreenshotScale);
            PlayerPrefs.Save();
        }
    }
}
