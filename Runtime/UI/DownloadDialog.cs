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
    /// Fetches the device name map, searches the backend by text/device/tags/date range, and downloads
    /// every checked capture data row.
    /// </summary>
    internal sealed class DownloadDialog : IDisposable
    {
        private const string AllDevicesLabel = "All";

        // Pale red so the black field text stays legible against the invalid state.
        private static readonly Color InvalidDateColor = new(1f, 0.75f, 0.75f);

        private readonly GameObject _dialogRoot;
        private readonly Dropdown _deviceDropdown = null!;
        private readonly InputField _queryInputField = null!;
        private readonly InputField _fromDateInputField = null!;
        private readonly InputField _toDateInputField = null!;
        private readonly Button _searchButton = null!;
        private readonly Button _downloadButton = null!;
        private readonly Button _closeButton = null!;
        private readonly Button _selectAllButton = null!;
        private readonly Button _deselectAllButton = null!;
        private readonly ListView _resultsListView;
        private readonly Color _dateFieldNormalColor;

        private readonly Config _config;
        private readonly bool _hasBackend;
        private bool _interactable = true;

        private IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> _deviceNameMap =
            Array.Empty<(string, string)>();

        private IReadOnlyList<Metadata> _searchResults = Array.Empty<Metadata>();

        private readonly List<string> _searchTags = new();
        private readonly TagFlow _tagFlow;

        public DownloadDialog(Config config, Func<DateTime>? today = null)
        {
            _config = config;
            _hasBackend = _config.Backend != null;
            today ??= () => DateTime.Today;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/DownloadDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            foreach (var dropdown in _dialogRoot.GetComponentsInChildren<Dropdown>())
            {
                switch (dropdown.name)
                {
                    case "Device":
                        _deviceDropdown = dropdown;
                        break;
                    default:
                        Debug.LogError($"Unknown Dropdown: {dropdown.name}");
                        break;
                }
            }

            foreach (var inputField in _dialogRoot.GetComponentsInChildren<InputField>())
            {
                switch (inputField.name)
                {
                    case "Query":
                        _queryInputField = inputField;
                        break;
                    case "FromDate":
                        _fromDateInputField = inputField;
                        break;
                    case "ToDate":
                        _toDateInputField = inputField;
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

            // Captured once from the prefab so OnDateTextChanged can restore it as a single stored color.
            _dateFieldNormalColor = _fromDateInputField.image!.color;
            var todayText = DateRangeRules.FormatDate(today());
            InitializeDateField(_fromDateInputField, todayText);
            InitializeDateField(_toDateInputField, todayText);

            _resultsListView = ListView.AttachTo(_dialogRoot, "ResultsScroll");
            _resultsListView.CheckedChanged = RefreshButtons;
            _selectAllButton.onClick.AddListener(() => _resultsListView.SetAllChecked(true));
            _deselectAllButton.onClick.AddListener(() => _resultsListView.SetAllChecked(false));

            // Built after the three name-scan loops above: TagFlow instantiates its own "AddTagButton"
            // under this prefab's hierarchy, and building it earlier would make the Button scan loop's
            // GetComponentsInChildren<Button>() snapshot pick it up as an "Unknown Button".
            _tagFlow = TagFlow.AttachTo(_dialogRoot);
            _tagFlow.Render(_searchTags);

            DrawDeviceDropdown();
            SetButtonsInteractable(true);
        }

        private void InitializeDateField(InputField field, string todayText)
        {
            // Text is set before the listener is wired, so the initial assignment does not repaint.
            field.text = todayText;
            field.onValueChanged.AddListener(_ => OnDateTextChanged(field));
        }

        public void Dispose()
        {
            if (_dialogRoot == null)
            {
                return;
            }

            _resultsListView.Dispose();
            _tagFlow.Dispose();
            Object.Destroy(_dialogRoot);
        }

        public async UniTask<DownloadDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default)
        {
            var completionSource = new UniTaskCompletionSource<DownloadDialogResult>();

            // Unlike MetadataDialog's assigned-tag removal, a search tag is a filter criterion, not
            // captured data -- removing it is inconsequential, so no ConfirmDialog is shown.
            _tagFlow.TagClicked = tag =>
            {
                _searchTags.Remove(tag);
                _tagFlow.Render(_searchTags);
            };
            _tagFlow.AddRequested = () =>
                AddTagDialog.ShowAndApplyAsync(_config, _searchTags, _tagFlow, cancellationToken).Forget();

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
                DrawDeviceDropdown();
                SetButtonsInteractable(true);
            }
        }

        private void DrawDeviceDropdown()
        {
            _deviceDropdown.ClearOptions();
            var options = new List<string> { AllDevicesLabel };
            options.AddRange(_deviceNameMap.Select(entry => entry.DeviceName));
            _deviceDropdown.AddOptions(options);
            _deviceDropdown.RefreshShownValue();
        }

        private async UniTaskVoid HandleSearchAsync(CancellationToken cancellationToken)
        {
            SetButtonsInteractable(false);
            try
            {
                var deviceUniqueIdentifier = _deviceDropdown.value == 0
                    ? null
                    : _deviceNameMap[_deviceDropdown.value - 1].DeviceUniqueIdentifier;

                // No invalid-text fallback here: the Search button is only clickable while
                // DateRangeRules.IsValidRange holds (see RefreshButtons), so both fields parse.
                DateRangeRules.TryParseDate(_fromDateInputField.text, out var from);
                DateRangeRules.TryParseDate(_toDateInputField.text, out var to);

                _searchResults = await _config.Backend!.SearchAsync(
                    new SearchQuery(_queryInputField.text, deviceUniqueIdentifier, _searchTags, from, to),
                    cancellationToken);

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
                    await _config.Backend!.DownloadAsync(metadata, destinationDirectory, cancellationToken);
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

        private void OnDateTextChanged(InputField field)
        {
            field.image!.color = DateRangeRules.TryParseDate(field.text, out _)
                ? _dateFieldNormalColor
                : InvalidDateColor;
            RefreshButtons();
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
            // disabled alongside it because without a search there is nothing to download.
            _searchButton.interactable = _interactable && _hasBackend &&
                                         DateRangeRules.IsValidRange(_fromDateInputField.text,
                                             _toDateInputField.text);
            _downloadButton.interactable = _interactable && _hasBackend && _resultsListView.CheckedCount > 0;
            _selectAllButton.interactable = _interactable;
            _deselectAllButton.interactable = _interactable;
            _closeButton.interactable = _interactable;
            _tagFlow.SetInteractable(_interactable);
        }
    }
}
