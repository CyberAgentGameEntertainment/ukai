// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Datastore;
using Ukai.Internals;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    internal sealed class ManageDialog : IDisposable
    {
        private static readonly Color SelectedRowColor = new(0.75f, 0.88f, 1f);
        private static readonly Color NormalRowColor = Color.white;

        private readonly GameObject _dialogRoot;
        private readonly Dropdown? _sourceDropdown;
        private readonly Text _descriptionText;
        private readonly Text _captureDateTimeText;
        private readonly ScrollRect _yamlFileScroll;
        private readonly RectTransform _yamlFileContent;
        private readonly GameObject _yamlFileCellPrefab;
        private readonly List<Image> _yamlFileRowImages = new();
        private readonly Button _editButton = null!;
        private readonly Button _deleteButton = null!;
        private readonly Button _closeButton = null!;

        private readonly Config _config;
        private readonly List<YamlEntity>? _testYamlEntities;
        private List<YamlEntity> _yamlEntities = null!;
        private int _selectedEntryIndex = -1;

        public ManageDialog(Config config, List<YamlEntity>? testYamlEntities = null)
        {
            _config = config;
            _testYamlEntities = testYamlEntities;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ManageDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);
            _yamlFileCellPrefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/YamlFileCell");

            foreach (var dropdown in _dialogRoot.GetComponentsInChildren<Dropdown>())
            {
                switch (dropdown.name)
                {
                    case "Source":
                        _sourceDropdown = dropdown;
                        _sourceDropdown.onValueChanged.AddListener(_ => DrawYamlFileList());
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

            _descriptionText = _dialogRoot.GetComponentsInChildren<Text>().First(x => x.name == "Description");
            _captureDateTimeText =
                _dialogRoot.GetComponentsInChildren<Text>().First(x => x.name == "CaptureDateTime");
            _yamlFileScroll = _dialogRoot.GetComponentsInChildren<ScrollRect>().First(x => x.name == "YamlFileScroll");
            _yamlFileContent =
                _dialogRoot.GetComponentsInChildren<RectTransform>().First(x => x.name == "YamlFileContent");

            DrawYamlFileList();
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
                _config.FilePath = _yamlEntities[_selectedEntryIndex].YamlFilePath;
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

                var metadata = _yamlEntities[_selectedEntryIndex].Metadata;
                var shouldDeleteFromBackend =
                    BackendRules.ShouldDeleteFromBackend(_config.Backend, metadata, SystemInfo.deviceUniqueIdentifier);
                var message = shouldDeleteFromBackend
                    ? "Delete this captured data from the backend and this device?"
                    : "Delete this captured data?";

                using var confirmDialog = new ConfirmDialog(_config);
                var confirmed = await confirmDialog.ShowDialogAsync(message, cancellationToken);

                if (confirmed)
                {
                    if (shouldDeleteFromBackend && !await TryDeleteFromBackendAsync(metadata, cancellationToken))
                    {
                        return; // keep local files when backend deletion fails
                    }

                    CapturedDataStore.Delete(_config);
                    DrawYamlFileList();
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

        private async UniTask<bool> TryDeleteFromBackendAsync(Metadata metadata, CancellationToken cancellationToken)
        {
            try
            {
                await _config.Backend!.DeleteAsync(metadata, cancellationToken);
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await ErrorDialog.ShowAsync(_config, "Failed to delete capture data from the backend.", e,
                    cancellationToken);
                return false;
            }
        }

        private void DrawYamlFileList()
        {
            _yamlEntities = YamlEntity.Resolve(_sourceDropdown, _testYamlEntities, _config);
            RebuildYamlFileRows();

            if (_yamlEntities.Count == 0)
            {
                _selectedEntryIndex = -1;
                _editButton.interactable = false;
                _deleteButton.interactable = false;
                ClearDetails();
                return;
            }

            // Preselect entry matching config.FilePath
            var matchIndex = _yamlEntities.FindIndex(e => e.YamlFilePath == _config.FilePath);
            var initialIndex = matchIndex >= 0 ? matchIndex : 0;
            SelectEntry(initialIndex);
        }

        private void RebuildYamlFileRows()
        {
            _yamlFileRowImages.Clear();
            foreach (var child in _yamlFileContent.Cast<Transform>().ToArray())
            {
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }

            for (var i = 0; i < _yamlEntities.Count; i++)
            {
                var entity = _yamlEntities[i];
                var index = i; // captured per-row; do not reuse the loop variable in the closure below

                var cellGo = Object.Instantiate(_yamlFileCellPrefab, _yamlFileContent, false);
                cellGo.name = $"YamlFile:{Path.GetFileNameWithoutExtension(entity.YamlFilePath)}";

                var cellTexts = cellGo.GetComponentsInChildren<Text>();
                cellTexts.First(x => x.name == "Subject").text = entity.Metadata.Title ?? string.Empty;
                cellTexts.First(x => x.name == "DeviceName").text =
                    entity.Metadata.CaptureConditions.DeviceName ?? string.Empty;

                _yamlFileRowImages.Add(cellGo.GetComponent<Image>());
                cellGo.GetComponent<Button>().onClick.AddListener(() => SelectEntry(index));
            }

            // VerticalLayoutGroup.preferredHeight is a value cached by CalculateLayoutInputVertical(),
            // which only runs during an actual layout rebuild pass -- reading LayoutUtility.GetPreferredHeight
            // without forcing one first would see a stale (usually zero) value.
            LayoutRebuilder.ForceRebuildLayoutImmediate(_yamlFileContent);
            var contentHeight = LayoutUtility.GetPreferredHeight(_yamlFileContent);
            _yamlFileContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, contentHeight);
            _yamlFileScroll.verticalNormalizedPosition = 1f;
        }

        private void SelectEntry(int index)
        {
            _selectedEntryIndex = index;
            _config.FilePath = _yamlEntities[index].YamlFilePath;
            RefreshRowHighlights();
            DrawDetails(_yamlEntities[index]);
        }

        private void RefreshRowHighlights()
        {
            for (var i = 0; i < _yamlFileRowImages.Count; i++)
            {
                _yamlFileRowImages[i].color = i == _selectedEntryIndex ? SelectedRowColor : NormalRowColor;
            }
        }

        private void DrawDetails(YamlEntity entity)
        {
            _descriptionText.text = entity.Metadata.Description ?? string.Empty;
            _captureDateTimeText.text =
                MetadataDisplayRules.FormatCaptureDateTime(entity.Metadata.CaptureConditions.CaptureDateTime);
        }

        private void ClearDetails()
        {
            _descriptionText.text = string.Empty;
            _captureDateTimeText.text = string.Empty;
        }
    }
}
