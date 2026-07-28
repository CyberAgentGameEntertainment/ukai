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
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    /// <summary>
    /// Fetches the device name map, searches the backend, and downloads the selected capture data.
    /// </summary>
    internal sealed class DownloadDialog : IDisposable
    {
        private const string AllDevicesLabel = "All";

        private readonly GameObject _dialogRoot;
        private readonly Dropdown _deviceDropdown = null!;
        private readonly InputField _queryInputField = null!;
        private readonly Dropdown _resultsDropdown = null!;
        private readonly Text _metadataText;
        private readonly Button _searchButton = null!;
        private readonly Button _downloadButton = null!;
        private readonly Button _closeButton = null!;

        private readonly Config _config;
        private IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> _deviceNameMap =
            Array.Empty<(string, string)>();
        private IReadOnlyList<Metadata> _searchResults = Array.Empty<Metadata>();

        private readonly List<string> _searchTags = new();
        private readonly TagFlow _tagFlow;
        private readonly DialogBodyResizer _bodyResizer;

        public DownloadDialog(Config config)
        {
            _config = config;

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
                    case "Results":
                        _resultsDropdown = dropdown;
                        _resultsDropdown.onValueChanged.AddListener(DrawMetadata);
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
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }

            _metadataText = _dialogRoot.GetComponentsInChildren<Text>().First(x => x.name == "Metadata");

            // Built after the three name-scan loops above: TagFlow instantiates its own "AddTagButton"
            // under this prefab's hierarchy, and building it earlier would make the Button scan loop's
            // GetComponentsInChildren<Button>() snapshot pick it up as an "Unknown Button".
            var dialogBackground = _dialogRoot.GetComponentsInChildren<RectTransform>(true)
                .First(t => t.name == "DialogBackground");
            var dialogBody = _dialogRoot.GetComponentsInChildren<RectTransform>(true)
                .First(t => t.name == "DialogBody");
            var tagFlowRoot = _dialogRoot.GetComponentsInChildren<RectTransform>(true)
                .First(t => t.name == "TagFlow");

            _bodyResizer = new DialogBodyResizer(dialogBody, dialogBackground);
            _tagFlow = new TagFlow(tagFlowRoot, TagFlowMetrics.Default) { HeightChanged = _bodyResizer.Grow };
            _tagFlow.Render(_searchTags);

            DrawDeviceDropdown();
        }

        public void Dispose()
        {
            if (_dialogRoot == null)
            {
                return;
            }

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
            _tagFlow.AddRequested = () => HandleAddTagAsync(cancellationToken).Forget();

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

                _searchResults = await _config.Backend!.SearchAsync(
                    new SearchQuery(_queryInputField.text, deviceUniqueIdentifier, _searchTags), cancellationToken);

                _resultsDropdown.ClearOptions();
                _resultsDropdown.AddOptions(_searchResults.Select(m => m.Title ?? string.Empty).ToList());
                _resultsDropdown.RefreshShownValue();

                if (_searchResults.Count > 0)
                {
                    _resultsDropdown.value = 0;
                    _resultsDropdown.onValueChanged.Invoke(0);
                }
                else
                {
                    _metadataText.text = string.Empty;
                }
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

        private void DrawMetadata(int index)
        {
            if (_searchResults.Count == 0)
            {
                return;
            }

            _metadataText.text = _config.SerializeToString(_searchResults[index]);
        }

        private async UniTaskVoid HandleDownloadAsync(CancellationToken cancellationToken)
        {
            if (_searchResults.Count == 0)
            {
                return;
            }

            SetButtonsInteractable(false);
            try
            {
                var metadata = _searchResults[_resultsDropdown.value];
                var destinationDirectory =
                    Config.GetDownloadedDeviceDirectory(metadata.CaptureConditions.DeviceUniqueIdentifier);
                await _config.Backend!.DownloadAsync(metadata, destinationDirectory, cancellationToken);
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
            _searchButton.interactable = interactable;
            _downloadButton.interactable = interactable;
            _closeButton.interactable = interactable;
            _tagFlow.SetInteractable(interactable);
        }

        /// <summary>Handles a click on the "+ Add" button: show <see cref="AddTagDialog"/>, then append.</summary>
        private async UniTaskVoid HandleAddTagAsync(CancellationToken cancellationToken)
        {
            try
            {
                using var dialog = new AddTagDialog(_config);
                var result = await dialog.ShowDialogAsync(_searchTags, cancellationToken);
                if (result.IsAdded && !_searchTags.Contains(result.Tag!, StringComparer.Ordinal))
                {
                    _searchTags.Add(result.Tag!);
                    _tagFlow.Render(_searchTags);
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
        }
    }
}
