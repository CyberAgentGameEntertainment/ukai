// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Internals;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ukai.UI
{
    internal sealed class ManageDialog : IDisposable
    {
        private const string YamlExtension = ".yaml";
        private const float ScreenshotMaxWidth = 320f - 20f;

        private readonly GameObject _dialogRoot;
        private readonly Dropdown _yamlFileDropdown;
        private readonly RectTransform _detailContent;
        private readonly Text _metadataText;
        private readonly RawImage _screenshotImage;
        private readonly Button _editButton;
        private readonly Button _deleteButton;
        private readonly Button _closeButton;

        private readonly Config _config;
        private List<YamlEntity> _yamlEntities;

        public ManageDialog(Config config, List<YamlEntity> testYamlEntities = null)
        {
            _config = config;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ManageDialog");
            _dialogRoot = Object.Instantiate(prefab, canvas.transform, false);

            foreach (var dropdown in _dialogRoot.GetComponentsInChildren<Dropdown>())
            {
                switch (dropdown.name)
                {
                    case "YamlFile":
                        _yamlFileDropdown = dropdown;
                        _yamlFileDropdown.onValueChanged.AddListener(DrawMetadata);
                        break;
                    default:
                        Debug.LogError($"Unknown Dropdown: {dropdown.name}");
                        break;
                }
            }

            foreach (var button in _dialogRoot.GetComponentsInChildren<Button>())
            {
                switch (button.name)
                {
                    case "EditButton":
                        _editButton = button;
                        break;
                    case "DeleteButton":
                        _deleteButton = button;
                        break;
                    case "CloseButton":
                        _closeButton = button;
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }

            _metadataText = _dialogRoot.GetComponentsInChildren<Text>().First(x => x.name == "Metadata");
            _screenshotImage = _dialogRoot.GetComponentsInChildren<RawImage>().First(x => x.name == "Screenshot");
            _screenshotImage.texture = new Texture2D(0, 0);
            _detailContent = _metadataText.transform.parent.GetComponent<RectTransform>();

            DrawYamlFileDropdown(testYamlEntities);
        }

        public void Dispose()
        {
            if (_dialogRoot == null) return;
            Object.Destroy(_dialogRoot);
        }

        public async UniTask<ManageDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default)
        {
            var completionSource = new UniTaskCompletionSource<ManageDialogResult>();

            _editButton.onClick.RemoveAllListeners();
            _editButton.onClick.AddListener(() =>
            {
                if (_yamlEntities.Count == 0) return;
                _config.FilePath = _yamlEntities[_yamlFileDropdown.value].YamlFilePath;
                completionSource.TrySetResult(ManageDialogResult.Edit);
            });

            _closeButton.onClick.RemoveAllListeners();
            _closeButton.onClick.AddListener(() =>
            {
                completionSource.TrySetResult(ManageDialogResult.Close);
            });

            _deleteButton.onClick.RemoveAllListeners();
            _deleteButton.onClick.AddListener(() => HandleDeleteAsync(cancellationToken).Forget());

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

        private async UniTaskVoid HandleDeleteAsync(CancellationToken cancellationToken)
        {
            try
            {
                _deleteButton.interactable = false;

                using var confirmDialog = new ConfirmDialog(_config);
                var confirmed = await confirmDialog.ShowDialogAsync("Delete this captured data?", cancellationToken);

                if (confirmed)
                {
                    CapturedDataStore.Delete(_config);
                    DrawYamlFileDropdown();
                }
            }
            catch (OperationCanceledException)
            {
                // silently exit on cancellation
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                if (_yamlEntities.Count > 0)
                {
                    _deleteButton.interactable = true;
                }
            }
        }

        private void DrawYamlFileDropdown(List<YamlEntity> testYamlEntities = null)
        {
            _yamlEntities = testYamlEntities ?? ReadYamlFiles(_config.DirectoryPath);

            if (_yamlEntities.Count == 0)
            {
                _yamlFileDropdown.ClearOptions();
                _yamlFileDropdown.RefreshShownValue();
                _editButton.interactable = false;
                _deleteButton.interactable = false;
                _metadataText.text = string.Empty;
                return;
            }

            _yamlFileDropdown.ClearOptions();
            _yamlFileDropdown.AddOptions(_yamlEntities.Select(x => x.DisplayName).ToList());
            _yamlFileDropdown.RefreshShownValue();

            // Preselect entry matching config.FilePath
            var matchIndex = _yamlEntities.FindIndex(e => e.YamlFilePath == _config.FilePath);
            var initialIndex = matchIndex >= 0 ? matchIndex : 0;
            _yamlFileDropdown.value = initialIndex;
            _yamlFileDropdown.onValueChanged.Invoke(initialIndex);
        }

        private List<YamlEntity> ReadYamlFiles(string directoryPath)
        {
            if (!Directory.Exists(directoryPath))
            {
                return new List<YamlEntity>();
            }

            return Directory.GetFiles(directoryPath)
                .Where(x => x.EndsWith(YamlExtension))
                .OrderByDescending(x => x)
                .Select(x => new YamlEntity(x, Config.GetMetadataPath(x), _config))
                .ToList();
        }

        private void DrawMetadata(int index)
        {
            if (_yamlEntities.Count == 0) return;

            var yamlEntity = _yamlEntities[_yamlFileDropdown.value];
            _config.FilePath = yamlEntity.YamlFilePath;

            _metadataText.text = yamlEntity.RawMetadata;
            _metadataText.rectTransform.sizeDelta =
                new Vector2(_metadataText.preferredWidth, _metadataText.preferredHeight);

            var screenshot = yamlEntity.Metadata.LastScreenshot;
            if (string.IsNullOrEmpty(screenshot))
            {
                _screenshotImage.enabled = false;
            }
            else
            {
                var path = Path.Combine(_config.ScreenshotDirectory, screenshot);
                if (File.Exists(path))
                {
                    var bytes = File.ReadAllBytes(path);
                    var texture = _screenshotImage.texture as Texture2D;
                    texture.LoadImage(bytes);

                    var width = Math.Min(ScreenshotMaxWidth, texture!.width);
                    var height = (texture.height / (float)texture.width) * width;
                    _screenshotImage.rectTransform.sizeDelta = new Vector2(width, height);
                    _screenshotImage.enabled = true;
                }
                else
                {
                    _screenshotImage.enabled = false;
                }
            }

            _detailContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                _metadataText.preferredHeight +
                (_screenshotImage.isActiveAndEnabled ? _screenshotImage.rectTransform.sizeDelta.y : 0));

            var scrollRect = _detailContent.GetComponentInParent<ScrollRect>();
            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 1.0f;
            }
        }
    }
}
