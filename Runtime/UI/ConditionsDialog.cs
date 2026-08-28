// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Backends;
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
    /// Nested modal opened from <c>DownloadDialog</c>'s "Conditions" button: edits the date range,
    /// device, and tags that make up the search conditions, then applies them as a <see cref="SearchQuery"/>.
    /// </summary>
    internal sealed class ConditionsDialog : IDisposable
    {
        private const string AllDevicesLabel = "All";

        // Pale red so the black field text stays legible against the invalid state.
        private static readonly Color InvalidDateColor = new(1f, 0.75f, 0.75f);

        private readonly GameObject _dialogRoot;
        private readonly Dropdown _deviceDropdown = null!;
        private readonly InputField _fromDateInputField = null!;
        private readonly InputField _toDateInputField = null!;
        private readonly Button _okButton = null!;
        private readonly Button _cancelButton = null!;
        private readonly TagFlow _tagFlow;
        private readonly Color _dateFieldNormalColor;

        private readonly Config _config;
        private readonly List<string> _tags = new();

        public ConditionsDialog(Config config)
        {
            _config = config;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ConditionsDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            foreach (var dropdown in ComponentSearchBuffer<Dropdown>.GetComponentsInChildren(_dialogRoot))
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

            foreach (var inputField in ComponentSearchBuffer<InputField>.GetComponentsInChildren(_dialogRoot))
            {
                switch (inputField.name)
                {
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

            foreach (var button in ComponentSearchBuffer<Button>.GetComponentsInChildren(_dialogRoot))
            {
                switch (button.name)
                {
                    case "OkButton":
                        _okButton = button;
                        break;
                    case "CancelButton":
                        _cancelButton = button;
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }

            // Captured once from the prefab so OnDateTextChanged can restore it as a single stored color.
            _dateFieldNormalColor = _fromDateInputField.image!.color;
            _fromDateInputField.onValueChanged.AddListener(_ => OnDateTextChanged(_fromDateInputField));
            _toDateInputField.onValueChanged.AddListener(_ => OnDateTextChanged(_toDateInputField));
            _fromDateInputField.onEndEdit.AddListener(_ => NormalizeDateField(_fromDateInputField));
            _toDateInputField.onEndEdit.AddListener(_ => NormalizeDateField(_toDateInputField));

            // Built after the three name-scan loops above: TagFlow instantiates its own "AddTagButton"
            // under this prefab's hierarchy, and building it earlier would make the Button scan loop's
            // GetComponentsInChildren<Button>() snapshot pick it up as an "Unknown Button".
            _tagFlow = TagFlow.AttachTo(_dialogRoot);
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

        /// <summary>
        /// Shows the dialog, pre-populated from <paramref name="initial"/>. OK returns the entered
        /// conditions as <see cref="ConditionsDialogResult.Applied"/>; Cancel returns
        /// <see cref="ConditionsDialogResult.Cancelled"/> and discards any edits.
        /// </summary>
        public async UniTask<ConditionsDialogResult> ShowDialogAsync(SearchQuery initial,
            IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> deviceNameMap,
            CancellationToken cancellationToken = default)
        {
            DrawDeviceDropdown(deviceNameMap, initial.DeviceUniqueIdentifier);

            _fromDateInputField.SetTextWithoutNotify(initial.From?.ToString(DateRangeRules.Format) ?? string.Empty);
            _toDateInputField.SetTextWithoutNotify(initial.To?.ToString(DateRangeRules.Format) ?? string.Empty);

            _tags.Clear();
            _tags.AddRange(initial.Tags);
            _tagFlow.Render(_tags);

            var completionSource = new UniTaskCompletionSource<ConditionsDialogResult>();

            // Unlike MetadataDialog's assigned-tag removal, a search tag is a filter criterion, not
            // captured data -- removing it is inconsequential, so no ConfirmDialog is shown.
            _tagFlow.TagClicked = tag =>
            {
                _tags.Remove(tag);
                _tagFlow.Render(_tags);
            };
            _tagFlow.AddRequested = () =>
                AddTagDialog.ShowAndApplyAsync(_config, _tags, _tagFlow, cancellationToken).Forget();

            _okButton.onClick.RemoveAllListeners();
            _okButton.onClick.AddListener(() =>
                completionSource.TrySetResult(ConditionsDialogResult.Applied(BuildConditions(deviceNameMap))));

            _cancelButton.onClick.RemoveAllListeners();
            _cancelButton.onClick.AddListener(() =>
                completionSource.TrySetResult(ConditionsDialogResult.Cancelled()));

            // SetTextWithoutNotify above does not run OnDateTextChanged, so the gate needs an explicit
            // refresh here to reflect whatever initial (or blank) date text was just populated.
            RefreshOkButton();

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

        private SearchQuery BuildConditions(
            IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> deviceNameMap)
        {
            var deviceUniqueIdentifier = _deviceDropdown.value == 0
                ? null
                : deviceNameMap[_deviceDropdown.value - 1].DeviceUniqueIdentifier;

            return new SearchQuery(null, deviceUniqueIdentifier, _tags,
                DateRangeRules.TryParseDate(_fromDateInputField.text, DateTime.Today, out var from) ? from : null,
                DateRangeRules.TryParseDate(_toDateInputField.text, DateTime.Today, out var to) ? to : null);
        }

        private void DrawDeviceDropdown(IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> deviceNameMap,
            string? selectedDeviceUniqueIdentifier)
        {
            _deviceDropdown.ClearOptions();
            var options = new List<string> { AllDevicesLabel };
            foreach (var entry in deviceNameMap)
            {
                options.Add(entry.DeviceName);
            }

            _deviceDropdown.AddOptions(options);

            var deviceIndex = -1;
            for (var i = 0; i < deviceNameMap.Count; i++)
            {
                if (deviceNameMap[i].DeviceUniqueIdentifier == selectedDeviceUniqueIdentifier)
                {
                    deviceIndex = i;
                    break;
                }
            }

            // Falls back to "All" (index 0) both when no device was selected and when the selected
            // device has since dropped out of the fetched map.
            _deviceDropdown.SetValueWithoutNotify(deviceIndex >= 0 ? deviceIndex + 1 : 0);
            _deviceDropdown.RefreshShownValue();
        }

        // Writes with SetTextWithoutNotify: the tint (OnDateTextChanged) already reflects a parseable
        // value from the last keystroke, and re-normalizing already-canonical text (e.g. after Escape
        // restores the original) is a no-op via InputField's own unchanged-text early-out.
        private static void NormalizeDateField(InputField field)
        {
            if (DateRangeRules.TryParseDate(field.text, DateTime.Today, out var date))
            {
                field.SetTextWithoutNotify(date.ToString(DateRangeRules.Format));
            }
        }

        private void OnDateTextChanged(InputField field)
        {
            field.image!.color = DateRangeRules.IsBlankOrValidDate(field.text, DateTime.Today)
                ? _dateFieldNormalColor
                : InvalidDateColor;
            RefreshOkButton();
        }

        private void RefreshOkButton()
        {
            _okButton.interactable =
                DateRangeRules.IsValidRange(_fromDateInputField.text, _toDateInputField.text, DateTime.Today);
        }
    }
}
