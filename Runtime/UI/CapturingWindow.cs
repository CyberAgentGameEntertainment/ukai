// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using Ukai.VerifyStrategies;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    internal sealed class CapturingWindow : IDisposable
    {
        private const string PlayerPrefsKeyPrefix = "ukai.ui.captureingwindow.";
        private const string PlayerPrefsKeyX = PlayerPrefsKeyPrefix + "x";
        private const string PlayerPrefsKeyY = PlayerPrefsKeyPrefix + "y";

        private readonly GameObject _windowRoot;
        private readonly Text _progressText;

        public string ProgressMessage
        {
            get => _progressText.text;
            set => _progressText.text = value;
        }

        public CapturingWindow(Action onStopClick, int canvasSortingOrder,
            IReadOnlyList<IVerifyStrategy>? verifyStrategies = null)
        {
            var canvas = UkaiCanvas.GetInstance(canvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/CapturingWindow");
            _windowRoot = Object.Instantiate(prefab!, canvas.transform, false);
            _progressText = _windowRoot.GetComponentInChildren<Text>();

            var stopButton = _windowRoot.GetComponentInChildren<Button>();
            stopButton.onClick.AddListener(() => onStopClick.Invoke());

            SetWindowPosition(_windowRoot);
        }

        private static void SetWindowPosition(GameObject window)
        {
            var rectTransform = window.GetComponent<RectTransform>();
            var canvasRectTransform = window.transform.parent as RectTransform;
            var defaultX = 0;
            var defaultY = canvasRectTransform!.rect.height * 0.5f - rectTransform.rect.height * 0.75f;
            var x = PlayerPrefs.GetFloat(PlayerPrefsKeyX, defaultX);
            var y = PlayerPrefs.GetFloat(PlayerPrefsKeyY, defaultY);

            if (x < 0 || x >= canvasRectTransform.rect.width || y < 0 || y >= canvasRectTransform.rect.height)
            {
                x = defaultX;
                y = defaultY;
            }

            rectTransform.anchoredPosition = new Vector2(x, y);
        }

        public void SetErrorMessage(string message)
        {
            ProgressMessage = $"<color=red>{message}</color>";
            var stopButton = _windowRoot.GetComponentInChildren<Button>();
            stopButton.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            if (_windowRoot == null)
            {
                return;
            }

            var rectTransform = _windowRoot.GetComponent<RectTransform>();
            PlayerPrefs.SetFloat(PlayerPrefsKeyX, rectTransform.anchoredPosition.x);
            PlayerPrefs.SetFloat(PlayerPrefsKeyY, rectTransform.anchoredPosition.y);
            // PlayerPrefs.Save (banned as RS0030) is allowed here: disposing on capture stop is an
            // explicit save point, not the player loop.
#pragma warning disable RS0030
            PlayerPrefs.Save();
#pragma warning restore RS0030

            Object.Destroy(_windowRoot);
        }

        internal static void ClearPlayerPrefs()
        {
            PlayerPrefs.DeleteKey(PlayerPrefsKeyX);
            PlayerPrefs.DeleteKey(PlayerPrefsKeyY);
            // PlayerPrefs.Save (banned as RS0030) is allowed here: an explicit reset entry point,
            // not the player loop.
#pragma warning disable RS0030
            PlayerPrefs.Save();
#pragma warning restore RS0030
        }
    }
}
