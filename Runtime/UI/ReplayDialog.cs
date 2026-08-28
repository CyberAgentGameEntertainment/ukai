// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Extensions;
using Ukai.Internals;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    internal sealed class ReplayDialog : IDisposable
    {
        private const string PlayerPrefsKeyPrefix = "ukai.ui.replaydialog.";
        private const string PlayerPrefsKeyDelayMode = PlayerPrefsKeyPrefix + "delay-mode";
        private const string PlayerPrefsKeyTimeout = PlayerPrefsKeyPrefix + "timeout";
        private const string PlayerPrefsKeyFastReplay = PlayerPrefsKeyPrefix + "fast-replay";
        private const string PlayerPrefsKeyFastReplayPercent = PlayerPrefsKeyPrefix + "fast-replay-percent";
        private const string PlayerPrefsKeyFastReplayTimeScale = PlayerPrefsKeyPrefix + "fast-replay-timescale";
        private const string PlayerPrefsKeyLogException = PlayerPrefsKeyPrefix + "exception-log";
        private const string PlayerPrefsKeyVerboseLog = PlayerPrefsKeyPrefix + "verbose-log";
        private const string PlayerPrefsKeyVisualiser = PlayerPrefsKeyPrefix + "visualiser";
        private readonly GameObject _dialogRoot;
        private readonly Dropdown? _sourceDropdown;
        private readonly Dropdown _yamlFileDropdown = null!;
        private readonly Dropdown _delayModeDropdown = null!;
        private readonly InputField _finderTimeoutInputField = null!;
        private readonly Toggle _fastReplayToggle = null!;
        private readonly InputField _fastReplayPercentInputField = null!;
        private readonly InputField _fastReplayTimeScaleInputField = null!;
        private readonly List<GameObject> _customProperties = new();
        private readonly Toggle _logExceptionToggle = null!;
        private readonly Toggle _verboseLogToggle = null!;
        private readonly Toggle _visualiserToggle = null!;
        private readonly Button _closeButton = null!;
        private readonly Button _startButton = null!;
        private readonly Button? _editMetadataButton;

        private readonly Config _config;
        private readonly List<YamlEntity>? _testYamlEntities;
        private List<YamlEntity> _yamlEntities = null!;

        [SuppressMessage("ReSharper", "CognitiveComplexity")]
        public ReplayDialog(Config config, List<YamlEntity>? testYamlEntities = null)
        {
            _config = config;
            _testYamlEntities = testYamlEntities;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ReplayDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            foreach (var dropdown in ComponentSearchBuffer<Dropdown>.GetComponentsInChildren(_dialogRoot))
            {
                switch (dropdown.name)
                {
                    case "YamlFile":
                        _yamlFileDropdown = dropdown;
                        break;
                    case "DelayMode":
                        var delayMode = PlayerPrefs.GetInt(PlayerPrefsKeyDelayMode, (int)_config.DelayMode);
                        _delayModeDropdown = dropdown;
                        _delayModeDropdown.value = delayMode;
                        break;
                    case "Source":
                        _sourceDropdown = dropdown;
                        _sourceDropdown.onValueChanged.AddListener(_ => DrawYamlFileDropdown());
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
                    case "FinderTimeout":
                        var timeout = PlayerPrefs.GetInt(PlayerPrefsKeyTimeout, (int)_config.TimeoutSeconds);
                        _finderTimeoutInputField = inputField;
                        _finderTimeoutInputField.text = timeout.ToString();
                        break;
                    case "FastReplayPercent":
                        var percent = PlayerPrefs.GetInt(PlayerPrefsKeyFastReplayPercent, _config.FastReplayPercent);
                        _fastReplayPercentInputField = inputField;
                        _fastReplayPercentInputField.text = percent.ToString();
                        break;
                    case "FastReplayTimeScale":
                        var timescale =
                            PlayerPrefs.GetInt(PlayerPrefsKeyFastReplayTimeScale, _config.FastReplayTimeScale);
                        _fastReplayTimeScaleInputField = inputField;
                        _fastReplayTimeScaleInputField.text = timescale.ToString();
                        break;
                    default:
                        Debug.LogError($"Unknown InputField: {inputField.name}");
                        break;
                }
            }

            foreach (var toggle in ComponentSearchBuffer<Toggle>.GetComponentsInChildren(_dialogRoot))
            {
                switch (toggle.name)
                {
                    case "FastReplayEnabled":
                        var fastReplayDefault = _config.FastReplay ? 1 : 0;
                        var fastReplay = PlayerPrefs.GetInt(PlayerPrefsKeyFastReplay, fastReplayDefault) != 0;
                        _fastReplayToggle = toggle;
                        _fastReplayToggle.isOn = fastReplay;
                        break;
                    case "LogException":
                        var logExceptionDefault = _config.LogException ? 1 : 0;
                        var logException =
                            PlayerPrefs.GetInt(PlayerPrefsKeyLogException, logExceptionDefault) != 0;
                        _logExceptionToggle = toggle;
                        _logExceptionToggle.isOn = logException;
                        break;
                    case "VerboseLog":
                        var verboseDefault = _config.Verbose ? 1 : 0;
                        var verboseLog = PlayerPrefs.GetInt(PlayerPrefsKeyVerboseLog, verboseDefault) != 0;
                        _verboseLogToggle = toggle;
                        _verboseLogToggle.isOn = verboseLog;
                        break;
                    case "Visualiser":
                        var visualiserDefault = _config.Visualiser ? 1 : 0;
                        var visualiser = PlayerPrefs.GetInt(PlayerPrefsKeyVisualiser, visualiserDefault) != 0;
                        _visualiserToggle = toggle;
                        _visualiserToggle.isOn = visualiser;
                        break;
                    default:
                        Debug.LogError($"Unknown Toggle: {toggle.name}");
                        break;
                }
            }

            foreach (var button in ComponentSearchBuffer<Button>.GetComponentsInChildren(_dialogRoot))
            {
                switch (button.name)
                {
                    case "CloseButton":
                        _closeButton = button;
                        break;
                    case "StartButton":
                        _startButton = button;
                        break;
                    case "EditMetadataButton":
                        _editMetadataButton = button;
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }

            CreateCustomPropertyComponents();

            DrawYamlFileDropdown();
        }

        private void CreateCustomPropertyComponents()
        {
            if (_config.CustomProperties.Count == 0)
            {
                return;
            }

            var replayTab = _dialogRoot.GetComponentInChildrenByName<VerticalLayoutGroup>("ReplayTab");
            var parent = replayTab.GetComponentInChildrenByName<VerticalLayoutGroup>("CustomProperties");
            var height = 0f;

            foreach (var label in _config.CustomProperties.Keys)
            {
                GameObject go;
                var (type, value) = _config.CustomProperties[label];
                if (type == typeof(string))
                {
                    go = CreateCustomInputField(parent.transform, label, value);
                    height += 30f;
                }
                else if (type == typeof(bool))
                {
                    go = CreateCustomToggle(parent.transform, label, value);
                    height += 20f;
                }
                else
                {
                    Debug.LogError($"Unsupported custom property type: {type}");
                    continue;
                }

                _customProperties.Add(go);
            }

            var parentRect = parent.GetComponent<RectTransform>();
            parentRect.sizeDelta = new Vector2(parentRect.sizeDelta.x, height);

            var replayTabRect = replayTab.GetComponent<RectTransform>();
            var replayTabSize = replayTabRect.sizeDelta;
            replayTabRect.sizeDelta = new Vector2(replayTabSize.x, replayTabSize.y + height);

            var dialogBody = _dialogRoot.GetComponentInChildrenByName<VerticalLayoutGroup>("DialogBody");
            var dialogBodyRect = dialogBody.GetComponent<RectTransform>();
            var dialogBodySize = dialogBodyRect.sizeDelta;
            dialogBodyRect.sizeDelta = new Vector2(dialogBodySize.x, dialogBodySize.y + height);
        }

        private static GameObject CreateCustomInputField(Transform parent, string label, object? defaultValue)
        {
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/CustomInputFieldCell");
            var go = Object.Instantiate(prefab, parent, false);
            go.name = label;

            var text = go.GetComponentInChildren<Text>();
            text.text = label;

            var inputField = go.GetComponentInChildren<InputField>();
            inputField.name = label;

            var key = GetKeyFromLabel(label);
            var savedValue = PlayerPrefs.GetString(key, defaultValue != null ? defaultValue.ToString() : string.Empty);
            inputField.text = savedValue;

            return go;
        }

        private static GameObject CreateCustomToggle(Transform parent, string label, object? defaultValue)
        {
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/CustomToggleCell");
            var go = Object.Instantiate(prefab, parent, false);
            go.name = label;

            var toggle = go.GetComponentInChildren<Toggle>();
            toggle.name = label;

            var text = toggle.GetComponentInChildren<Text>();
            text.text = label;

            var key = GetKeyFromLabel(label);
            var savedValue = defaultValue != null &&
                             string.Equals(defaultValue.ToString(), "true", StringComparison.OrdinalIgnoreCase)
                ? 1
                : 0;
            var isOn = PlayerPrefs.GetInt(key, savedValue) != 0;
            toggle.isOn = isOn;

            return go;
        }

        private static string GetKeyFromLabel(string label)
        {
            return PlayerPrefsKeyPrefix + label.Replace(" ", "-").ToLowerInvariant();
        }

        public void Dispose()
        {
            if (_dialogRoot == null)
            {
                return;
            }

            Object.Destroy(_dialogRoot);
        }

        public async UniTask<ReplayDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default)
        {
            var completionSource = new UniTaskCompletionSource<ReplayDialogResult>();

            _startButton.onClick.RemoveAllListeners();
            _startButton.onClick.AddListener(() =>
            {
                ApplySettingsToConfig();
                completionSource.TrySetResult(ReplayDialogResult.Start);
            });

            if (_editMetadataButton != null)
            {
                _editMetadataButton.onClick.RemoveAllListeners();
                _editMetadataButton.onClick.AddListener(() =>
                {
                    ApplySettingsToConfig();
                    completionSource.TrySetResult(ReplayDialogResult.EditMetadata);
                });
            }

            _closeButton.onClick.RemoveAllListeners();
            _closeButton.onClick.AddListener(() =>
            {
                completionSource.TrySetResult(ReplayDialogResult.Close);
            });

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

        private void DrawYamlFileDropdown()
        {
            _yamlEntities = YamlEntity.Resolve(_sourceDropdown, _testYamlEntities, _config);
            if (_yamlEntities.Count == 0)
            {
                Debug.LogWarning($"No YAML files found.");
                _yamlFileDropdown.ClearOptions();
                _yamlFileDropdown.RefreshShownValue();
                _startButton.interactable = false;
                return;
            }

            var displayNames = new List<string>(_yamlEntities.Count);
            foreach (var entity in _yamlEntities)
            {
                displayNames.Add(entity.DisplayName);
            }

            _yamlFileDropdown.ClearOptions();
            _yamlFileDropdown.AddOptions(displayNames);
            _yamlFileDropdown.RefreshShownValue();

            var matchIndex = _yamlEntities.FindIndex(e => e.YamlFilePath == _config.FilePath);
            _yamlFileDropdown.value = matchIndex >= 0 ? matchIndex : 0;
        }


        private void ApplySettingsToConfig()
        {
            // _yamlEntities can be empty when the selected Source has no entries (e.g. no files
            // downloaded yet); the dialog remains operable, just without a selectable replay target.
            YamlEntity? yamlEntity = _yamlEntities.Count > 0 ? _yamlEntities[_yamlFileDropdown.value] : null;
            if (yamlEntity != null)
            {
                _config.FilePath = yamlEntity.Value.YamlFilePath;
            }

            _config.DelayMode = (DelayMode)_delayModeDropdown.value;

            if (!string.IsNullOrEmpty(_finderTimeoutInputField.text) &&
                int.TryParse(_finderTimeoutInputField.text, out var timeout))
            {
                _config.TimeoutSeconds = timeout;
            }

            _config.FastReplay = _fastReplayToggle.isOn;

            if (!string.IsNullOrEmpty(_fastReplayPercentInputField.text) &&
                int.TryParse(_fastReplayPercentInputField.text, out var percent))
            {
                _config.FastReplayPercent = percent;
                if (yamlEntity != null)
                {
                    _config.FastReplayActionCount = (int)(yamlEntity.Value.ActionCount * (percent / 100f));
                }
            }

            if (!string.IsNullOrEmpty(_fastReplayTimeScaleInputField.text) &&
                int.TryParse(_fastReplayTimeScaleInputField.text, out var timescale))
            {
                _config.FastReplayTimeScale = timescale;
            }

            _config.LogException = _logExceptionToggle.isOn;
            _config.Verbose = _verboseLogToggle.isOn;
            _config.Visualiser = _visualiserToggle.isOn;

            SaveCustomPropertiesToConfig();
            SaveSettings();
        }

        private void SaveCustomPropertiesToConfig()
        {
            foreach (var go in _customProperties)
            {
                var label = go.name;
                var (type, _) = _config.CustomProperties[label];
                if (type == typeof(string))
                {
                    var inputField = go.GetComponentInChildren<InputField>();
                    _config.CustomProperties[label] = (type, inputField.text);
                }
                else if (type == typeof(bool))
                {
                    var toggle = go.GetComponentInChildren<Toggle>();
                    _config.CustomProperties[label] = (type, toggle.isOn);
                }
                else
                {
                    Debug.LogError($"Unsupported custom property type: {type}");
                }
            }
        }

        private void SaveSettings()
        {
            PlayerPrefs.SetInt(PlayerPrefsKeyDelayMode, (int)_config.DelayMode);
            PlayerPrefs.SetInt(PlayerPrefsKeyTimeout, (int)_config.TimeoutSeconds);
            PlayerPrefs.SetInt(PlayerPrefsKeyFastReplay, _config.FastReplay ? 1 : 0);
            PlayerPrefs.SetInt(PlayerPrefsKeyFastReplayPercent, _config.FastReplayPercent);
            PlayerPrefs.SetInt(PlayerPrefsKeyFastReplayTimeScale, _config.FastReplayTimeScale);
            PlayerPrefs.SetInt(PlayerPrefsKeyLogException, _config.LogException ? 1 : 0);
            PlayerPrefs.SetInt(PlayerPrefsKeyVerboseLog, _config.Verbose ? 1 : 0);
            PlayerPrefs.SetInt(PlayerPrefsKeyVisualiser, _config.Visualiser ? 1 : 0);

            foreach (var label in _config.CustomProperties.Keys)
            {
                var key = GetKeyFromLabel(label);
                var (type, value) = _config.CustomProperties[label];
                if (type == typeof(string))
                {
                    PlayerPrefs.SetString(key, value?.ToString() ?? string.Empty);
                }
                else if (type == typeof(bool))
                {
                    PlayerPrefs.SetInt(key,
                        value != null && string.Equals(value.ToString(), "true", StringComparison.OrdinalIgnoreCase)
                            ? 1
                            : 0);
                }
                else
                {
                    Debug.LogError($"Unsupported custom property type: {type}");
                }
            }

            // PlayerPrefs.Save (banned as RS0030) is allowed here: the Start button commit is an
            // explicit save point, not the player loop.
#pragma warning disable RS0030
            PlayerPrefs.Save();
#pragma warning restore RS0030
        }

        internal static void ClearPlayerPrefs(Config? config = null)
        {
            PlayerPrefs.DeleteKey(PlayerPrefsKeyDelayMode);
            PlayerPrefs.DeleteKey(PlayerPrefsKeyTimeout);
            PlayerPrefs.DeleteKey(PlayerPrefsKeyFastReplay);
            PlayerPrefs.DeleteKey(PlayerPrefsKeyFastReplayPercent);
            PlayerPrefs.DeleteKey(PlayerPrefsKeyFastReplayTimeScale);
            PlayerPrefs.DeleteKey(PlayerPrefsKeyLogException);
            PlayerPrefs.DeleteKey(PlayerPrefsKeyVerboseLog);
            PlayerPrefs.DeleteKey(PlayerPrefsKeyVisualiser);

            if (config != null)
            {
                foreach (var label in config.CustomProperties.Keys)
                {
                    PlayerPrefs.DeleteKey(GetKeyFromLabel(label));
                }
            }

            // PlayerPrefs.Save (banned as RS0030) is allowed here: an explicit reset entry point,
            // not the player loop.
#pragma warning disable RS0030
            PlayerPrefs.Save();
#pragma warning restore RS0030
        }
    }
}
