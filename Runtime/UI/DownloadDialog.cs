// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Backends;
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
    /// <summary>
    /// Fetches the device name map, searches the backend by a search-syntax query string, and downloads
    /// every checked capture data row. Date range, device, and tag conditions are edited in the nested
    /// <see cref="ConditionsDialog"/> and folded into the query text on OK.
    /// </summary>
    internal sealed class DownloadDialog : IDisposable
    {
        private readonly GameObject _dialogRoot;
        private readonly InputField _queryInputField = null!;
        private readonly Button _conditionsButton = null!;
        private readonly Button _searchButton = null!;
        private readonly Button _downloadButton = null!;
        private readonly Button _closeButton = null!;
        private readonly Button _selectAllButton = null!;
        private readonly Button _deselectAllButton = null!;
        private readonly ListView _resultsListView;

        private readonly Config _config;
        private readonly bool _hasBackend;
        private bool _interactable = true;

        private IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> _deviceNameMap =
            Array.Empty<(string, string)>();

        private IReadOnlyList<Metadata> _searchResults = Array.Empty<Metadata>();

        public DownloadDialog(Config config)
        {
            _config = config;
            _hasBackend = _config.Backend != null;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/DownloadDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            foreach (var inputField in _dialogRoot.GetComponentsInChildren<InputField>())
            {
                switch (inputField.name)
                {
                    case "Query":
                        _queryInputField = inputField;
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
                    case "ConditionsButton":
                        _conditionsButton = button;
                        break;
                    case "SearchButton":
                        _searchButton = button;
                        break;
                    case "DownloadButton":
                        _downloadButton = button;
                        break;
                    case "CloseButton":
                        _closeButton = button;
                        break;
                    case "SelectAllButton":
                        _selectAllButton = button;
                        break;
                    case "DeselectAllButton":
                        _deselectAllButton = button;
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }

            _resultsListView = ListView.AttachTo(_dialogRoot, "ResultsScroll");
            _resultsListView.CheckedChanged = RefreshButtons;
            _selectAllButton.onClick.AddListener(() => _resultsListView.SetAllChecked(true));
            _deselectAllButton.onClick.AddListener(() => _resultsListView.SetAllChecked(false));
            _queryInputField.onValueChanged.AddListener(_ => RefreshButtons());

            SetButtonsInteractable(true);
        }

        public void Dispose()
        {
            if (_dialogRoot == null)
            {
                return;
            }

            _resultsListView.Dispose();
            Object.Destroy(_dialogRoot);
        }

        public async UniTask<DownloadDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default)
        {
            var completionSource = new UniTaskCompletionSource<DownloadDialogResult>();

            _conditionsButton.onClick.RemoveAllListeners();
            _conditionsButton.onClick.AddListener(() => HandleConditionsAsync(cancellationToken).Forget());

            _searchButton.onClick.RemoveAllListeners();
            _searchButton.onClick.AddListener(() => HandleSearchAsync(cancellationToken).Forget());

            _downloadButton.onClick.RemoveAllListeners();
            _downloadButton.onClick.AddListener(() => HandleDownloadAsync(cancellationToken).Forget());

            _closeButton.onClick.RemoveAllListeners();
            _closeButton.onClick.AddListener(() => completionSource.TrySetResult(DownloadDialogResult.Close));

            using (cancellationToken.Register(() => completionSource.TrySetCanceled(cancellationToken)))
            {
                _dialogRoot.SetActive(true);
                await RefreshDeviceNameMapAsync(cancellationToken);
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

        private async UniTask RefreshDeviceNameMapAsync(CancellationToken cancellationToken)
        {
            SetButtonsInteractable(false);
            try
            {
                var backend = _config.Backend;
                if (backend != null)
                {
                    var fetched = await backend.FetchDeviceNameMapAsync(cancellationToken);
                    _deviceNameMap = fetched;
                    new DeviceNameMap(fetched).Save(DeviceNameMap.DefaultPath);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _deviceNameMap = DeviceNameMap.Load(DeviceNameMap.DefaultPath).Entries;
                await ErrorDialog.ShowAsync(_config, "Failed to fetch device names from the backend.", e,
                    cancellationToken);
            }
            finally
            {
                SetButtonsInteractable(true);
            }
        }

        private async UniTaskVoid HandleConditionsAsync(CancellationToken cancellationToken)
        {
            SetButtonsInteractable(false);
            try
            {
                // Parsed fresh from the query text (rather than a remembered field) so a hand-edit made
                // to the query between two Conditions openings is not silently discarded.
                var currentConditions = SearchQuery.Parse(_queryInputField.text, DateTime.Today);
                using var dialog = new ConditionsDialog(_config);
                var result = await dialog.ShowDialogAsync(currentConditions, _deviceNameMap, cancellationToken);
                if (result.IsApplied)
                {
                    _queryInputField.SetTextWithoutNotify(result.Conditions!.ToQueryString());
                }
            }
            catch (OperationCanceledException)
            {
                // silently exit on cancellation
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await ErrorDialog.ShowAsync(_config, "Failed to set search conditions.", e, cancellationToken);
            }
            finally
            {
                SetButtonsInteractable(true);
            }
        }

        private async UniTaskVoid HandleSearchAsync(CancellationToken cancellationToken)
        {
            SetButtonsInteractable(false);
            try
            {
                var today = DateTime.Today;
                var query = SearchQuery.Parse(_queryInputField.text, today);
                if (query.From == null && query.To == null)
                {
                    query = query.WithDefaultDateRange(today);
                    _queryInputField.SetTextWithoutNotify(query.ToQueryString());
                }

                _searchResults = await _config.Backend!.SearchAsync(query, cancellationToken);

                // (DeviceUniqueIdentifier, CaptureDateTime) is the backend's row identity, so the row
                // name composed from both is structurally unique. Render clears all checks and fires
                // CheckedChanged, so the download gate below re-derives from an empty selection.
                _resultsListView.Render(_searchResults.Select(m => new ListViewItem(
                    $"Result:{m.CaptureConditions.DeviceUniqueIdentifier}:" +
                    m.CaptureConditions.CaptureDateTime.ToString(Config.CaptureTimestampFormat),
                    m.Title ?? string.Empty,
                    m.CaptureConditions.DeviceName ?? string.Empty)).ToList());
            }
            catch (OperationCanceledException)
            {
                // silently exit on cancellation
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await ErrorDialog.ShowAsync(_config, "Failed to search capture data.", e, cancellationToken);
            }
            finally
            {
                SetButtonsInteractable(true);
            }
        }

        private async UniTaskVoid HandleDownloadAsync(CancellationToken cancellationToken)
        {
            // Snapshot: the row toggles stay live during the async downloads, so the target set is
            // frozen up front -- toggling while a download runs must not change what gets downloaded.
            var targets = _resultsListView.CheckedIndices.Select(i => _searchResults[i]).ToList();

            SetButtonsInteractable(false);
            try
            {
                // Sequential, aborting on the first failure: one ErrorDialog, the dialog stays open,
                // and the checked state survives (nothing re-renders), so retry is a single click.
                foreach (var metadata in targets)
                {
                    var destinationDirectory =
                        Config.GetDownloadedDeviceDirectory(metadata.CaptureConditions.DeviceUniqueIdentifier);
                    await CaptureDataTransfer.DownloadAsync(_config.Backend!, metadata, destinationDirectory,
                        cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                // silently exit on cancellation
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await ErrorDialog.ShowAsync(_config, "Failed to download capture data.", e, cancellationToken);
            }
            finally
            {
                SetButtonsInteractable(true);
            }
        }

        private void SetButtonsInteractable(bool interactable)
        {
            _interactable = interactable;
            RefreshButtons();
        }

        private void RefreshButtons()
        {
            // Opened directly from a menu now, so Backend may be unset. Search would NRE via
            // _config.Backend! in HandleSearchAsync, so keep it disabled in that case; Download is
            // disabled alongside it because without a search there is nothing to download. Conditions
            // needs no backend -- it only edits the query text -- so it is gated on _interactable alone.
            _searchButton.interactable = _interactable && _hasBackend &&
                                         SearchQuery.IsSearchable(_queryInputField.text, DateTime.Today);
            _conditionsButton.interactable = _interactable;
            _downloadButton.interactable = _interactable && _hasBackend && _resultsListView.CheckedCount > 0;
            _selectAllButton.interactable = _interactable;
            _deselectAllButton.interactable = _interactable;
            _closeButton.interactable = _interactable;
        }
    }
}
