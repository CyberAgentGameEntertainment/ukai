// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    /// <summary>
    /// Displays action details with Resume/Step/Stop controls.
    /// </summary>
    internal sealed class ActionDetailWindow : IDisposable
    {
        private readonly Config _config;

        private readonly GameObject _windowRoot;
        private readonly Text _titleText;
        private readonly Text _errorMessage;
        private readonly Text _yamlText;
        private readonly RawImage _screenshotImage;
        private readonly RectTransform _detailContent;
        private readonly ScrollRect _detailScrollRect;

        private readonly Dictionary<IReplayableAction, Exception> _errorDictionary = new();

        private const float ScreenshotMaxWidth = 374f;

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_windowRoot != null)
            {
                Object.Destroy(_windowRoot);
            }
        }

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="config"></param>
        public ActionDetailWindow(Config config)
        {
            _config = config;

            var canvas = UkaiCanvas.GetInstance(config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ActionDetailWindow");
            _windowRoot = Object.Instantiate(prefab!, canvas.transform, false);
            _windowRoot.SetActive(false);

            _titleText = _windowRoot.GetComponentsInChildren<Text>(true).First(t => t.name == "Title");
            _errorMessage = _windowRoot.GetComponentsInChildren<Text>(true).First(t => t.name == "ErrorMessage");
            _yamlText = _windowRoot.GetComponentsInChildren<Text>(true).First(t => t.name == "Yaml");
            _screenshotImage = _windowRoot.GetComponentsInChildren<RawImage>(true).First(t => t.name == "Screenshot");
            _screenshotImage.texture = new Texture2D(0, 0);
            _detailContent = _screenshotImage.transform.parent.GetComponent<RectTransform>();
            _detailScrollRect = _detailContent.GetComponentInParent<ScrollRect>(true);
        }

        public void DisplayActionDetail(IReplayableAction action, Exception? e = null)
        {
            if (_errorDictionary.TryGetValue(action, out var knownException))
            {
                e ??= knownException;
            }
            else if (e != null)
            {
                _errorDictionary.Add(action, e);
            }

            _titleText.text = string.IsNullOrEmpty(action.IconText)
                ? action.GetType().Name
                : $"{action.GetType().Name} ({action.IconText})";

            var yOffset = -5f;

            if (e == null)
            {
                _errorMessage.gameObject.SetActive(false);
            }
            else
            {
                _errorMessage.text = e.ToString();
                _errorMessage.rectTransform.anchoredPosition = new Vector2(5f, yOffset);
                _errorMessage.gameObject.SetActive(true);
                yOffset -= _errorMessage.preferredHeight + 10f;
            }

            // Downloaded capture data can have a recorded Screenshot filename with no local file
            // (screenshot upload/download is not implemented on the backend yet), so a non-empty
            // Screenshot does not guarantee File.ReadAllBytes below will find anything.
            var path = string.IsNullOrEmpty(action.Screenshot)
                ? null
                : Path.GetFullPath(Path.Combine(_config.ScreenshotDirectory, action.Screenshot));

            if (path == null || !File.Exists(path))
            {
                _screenshotImage.gameObject.SetActive(false);
            }
            else
            {
                var bytes = File.ReadAllBytes(path);
                var texture = _screenshotImage.texture as Texture2D;
                texture.LoadImage(bytes); // load png as ARGB32 format
                if (texture == null)
                {
                    _screenshotImage.gameObject.SetActive(false);
                }
                else
                {
                    var width = Math.Min(ScreenshotMaxWidth, texture.width);
                    var height = texture.height / (float)texture.width * width;
                    _screenshotImage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                    _screenshotImage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                    _screenshotImage.rectTransform.anchoredPosition = new Vector2(3f, yOffset);
                    _screenshotImage.gameObject.SetActive(true);
                    yOffset -= height + 10f;
                }
            }

            _yamlText.text = _config.SerializeToString(action);
            _yamlText.rectTransform.anchoredPosition = new Vector2(5f, yOffset);

            _detailContent.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Vertical, _yamlText.rectTransform.sizeDelta.y - yOffset);
            _detailScrollRect.verticalNormalizedPosition = 1.0f;

            _windowRoot.SetActive(true);
        }

        public void Hide()
        {
            _windowRoot.SetActive(false);
        }
    }
}
