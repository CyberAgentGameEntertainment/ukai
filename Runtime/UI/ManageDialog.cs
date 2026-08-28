// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Datastore;
using Ukai.Internals;
using Ukai.UI.Common;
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
        private readonly GameObject _dialogRoot;
        private readonly Dropdown? _sourceDropdown;
        private readonly ListView _yamlFileListView;
        private readonly Button _selectAllButton = null!;
        private readonly Button _deselectAllButton = null!;
        private readonly Button _editButton = null!;
        private readonly Button _deleteButton = null!;
        private readonly Button _closeButton = null!;

        private readonly Config _config;
        private readonly List<YamlEntity>? _testYamlEntities;
        private List<YamlEntity> _yamlEntities = null!;

        private IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> _deviceNameMap =
            Array.Empty<(string, string)>();

        public ManageDialog(Config config, List<YamlEntity>? testYamlEntities = null)
        {
            _config = config;
            _testYamlEntities = testYamlEntities;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ManageDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            foreach (var dropdown in ComponentSearchBuffer<Dropdown>.GetComponentsInChildren(_dialogRoot))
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

            foreach (var button in ComponentSearchBuffer<Button>.GetComponentsInChildren(_dialogRoot))
            {
                switch (button.name)
                {
                    case "SelectAllButton":
                        _selectAllButton = button;
                        break;
                    case "DeselectAllButton":
                        _deselectAllButton = button;
                        break;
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

            _yamlFileListView = ListView.AttachTo(_dialogRoot, "YamlFileScroll");
            _yamlFileListView.CheckedChanged = RefreshActionButtons;
            _selectAllButton.onClick.AddListener(() => _yamlFileListView.SetAllChecked(true));
            _deselectAllButton.onClick.AddListener(() => _yamlFileListView.SetAllChecked(false));
        }

        public void Dispose()
        {
            _yamlFileListView.Dispose(); // unsubscribes ScrollRect.onValueChanged before the hierarchy goes away
            if (_dialogRoot == null) return;
            Object.Destroy(_dialogRoot);
        }

        public async UniTask<ManageDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default)
        {
            var completionSource = new UniTaskCompletionSource<ManageDialogResult>();

            void ResolveEdit(int index)
            {
                _config.FilePath = _yamlEntities[index].YamlFilePath;
                completionSource.TrySetResult(ManageDialogResult.Edit);
            }

            _editButton.onClick.RemoveAllListeners();
            _editButton.onClick.AddListener(() =>
            {
                var checkedIndices = _yamlFileListView.CheckedIndices;
                if (checkedIndices.Count != 1) return; // the button is only interactable with exactly one checked
                ResolveEdit(checkedIndices[0]);
            });

            // Deliberately not CheckedIndices: a body double-click never checks the row at all, and
            // a checkbox double-click flips the row's Toggle twice (net unchanged) -- either way the
            // checked set can't identify which row was double-clicked. The index comes from the
            // double-clicked cell itself.
            _yamlFileListView.ItemDoubleClicked = ResolveEdit;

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
                    // Drawn here rather than in the constructor: the row labels need the fetched map,
                    // and drawing once after the fetch avoids a second disk resolve and a
                    // check-clearing redraw.
                    _deviceNameMap = await _config.DeviceNames.GetAsync(_config.Backend, cancellationToken);
                    DrawYamlFileList();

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

                var targets = new List<YamlEntity>();
                foreach (var index in _yamlFileListView.CheckedIndices)
                {
                    targets.Add(_yamlEntities[index]);
                }

                var ownDeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier;
                var anyFromBackend = false;
                foreach (var target in targets)
                {
                    if (BackendRules.ShouldDeleteFromBackend(_config.Backend, target.Metadata,
                            ownDeviceUniqueIdentifier))
                    {
                        anyFromBackend = true;
                        break;
                    }
                }

                var message = anyFromBackend
                    ? "Delete the selected captured data from the backend and this device?"
                    : "Delete the selected captured data?";

                using var confirmDialog = new ConfirmDialog(_config);
                var confirmed = await confirmDialog.ShowDialogAsync(message, cancellationToken);

                if (confirmed)
                {
                    foreach (var target in targets)
                    {
                        var fromBackend = BackendRules.ShouldDeleteFromBackend(_config.Backend, target.Metadata,
                            ownDeviceUniqueIdentifier);
                        if (fromBackend && !await TryDeleteFromBackendAsync(target.Metadata, cancellationToken))
                        {
                            continue; // keep this entry's local files when backend deletion fails
                        }

                        _config.FilePath = target.YamlFilePath;
                        CapturedDataStore.Delete(_config);
                    }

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
                // Re-derive both buttons from the checked state: after a confirmed delete the list
                // was re-rendered with every toggle off (both disabled); after a dismiss the
                // toggles are unchanged (both restored).
                RefreshActionButtons();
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
            var items = new List<ListViewItem>(_yamlEntities.Count);
            foreach (var e in _yamlEntities)
            {
                items.Add(new ListViewItem(
                    $"YamlFile:{Path.GetFileNameWithoutExtension(e.YamlFilePath)}",
                    e.Metadata.Title ?? string.Empty,
                    DeviceNameMapCache.FindName(_deviceNameMap, e.Metadata.CaptureConditions.DeviceUniqueIdentifier)));
            }

            _yamlFileListView.Render(items);
        }

        private void RefreshActionButtons()
        {
            var checkedCount = _yamlFileListView.CheckedCount;
            _editButton.interactable = checkedCount == 1;
            _deleteButton.interactable = checkedCount >= 1;
        }
    }
}
