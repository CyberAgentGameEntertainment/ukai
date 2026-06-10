// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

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
        private const string YamlExtension = ".yaml";
        private const float ScreenshotMaxWidth = 320f - 20f;

        private readonly GameObject _dialogRoot;
        private readonly Dropdown _yamlFileDropdown;
        private readonly Dropdown _tabSelectDropdown;
        private bool IsReplayTab => _tabSelectDropdown.value == 0;
        private bool IsManualTab => _tabSelectDropdown.value == 1;

        // Replay Tab
        private readonly GameObject _replayTab;
        private readonly Dropdown _delayModeDropdown;
        private readonly InputField _finderTimeoutInputField;
        private readonly Toggle _fastReplayToggle;
        private readonly InputField _fastReplayPercentInputField;
        private readonly InputField _fastReplayTimeScaleInputField;
        private readonly List<GameObject> _customProperties = new();
        private readonly Toggle _logExceptionToggle;
        private readonly Toggle _verboseLogToggle;
        private readonly Toggle _visualiserToggle;
        private readonly Button _closeButton;
        private readonly Button _startButton;

        // Manage Tab
        private readonly GameObject _manageTab;
        private readonly RectTransform _detailContent;
        private readonly Text _metadataText;
        private readonly RawImage _screenshotImage;
        private readonly Toggle _deleteModeToggle;
        private readonly Button _editButton;
        private readonly Button _deleteButton;

        private readonly Config _config;
        private List<YamlEntity> _yamlEntities; // file name without path

        [SuppressMessage("ReSharper", "CognitiveComplexity")]
        public ReplayDialog(Config config, List<YamlEntity> testYamlEntities = null)
        {
            _config = config;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ReplayDialog");
            _dialogRoot = Object.Instantiate(prefab, canvas.transform, false);

            foreach (var dropdown in _dialogRoot.GetComponentsInChildren<Dropdown>())
            {
                switch (dropdown.name)
                {
                    case "Device":
                        dropdown.ClearOptions();
                        dropdown.AddOptions(new List<string> { "MyDevice" });
                        dropdown.value = 0;
                        dropdown.RefreshShownValue();
                        break;
                    case "YamlFile":
                        _yamlFileDropdown = dropdown;
                        _yamlFileDropdown.onValueChanged.AddListener(DrawMetadata);
                        // Note: default value is set after reading YAML files.
                        break;
                    case "TabSelect":
                        _tabSelectDropdown = dropdown;
                        _tabSelectDropdown.ClearOptions();
                        _tabSelectDropdown.AddOptions(new List<string> { "Replay", "Manage captured data" });
                        _tabSelectDropdown.onValueChanged.AddListener(value =>
                        {
                            _replayTab!.SetActive(value == 0);
                            _startButton!.gameObject.SetActive(value == 0);
                            _manageTab!.SetActive(value == 1);
                            _deleteModeToggle!.isOn = false;
                            _editButton!.gameObject.SetActive(value == 1);
                            _deleteButton!.gameObject.SetActive(false);
                            DrawMetadata(_tabSelectDropdown.value);
                        });
                        break;
                    case "DelayMode":
                        var delayMode = PlayerPrefs.GetInt(PlayerPrefsKeyDelayMode, (int)_config.DelayMode);
                        _delayModeDropdown = dropdown;
                        _delayModeDropdown.value = delayMode;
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

            foreach (var toggle in _dialogRoot.GetComponentsInChildren<Toggle>())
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
                    case "DeleteMode":
                        _deleteModeToggle = toggle;
                        _deleteModeToggle.onValueChanged.AddListener((deleteMode) =>
                        {
                            _editButton?.gameObject.SetActive(!deleteMode);
                            _deleteButton?.gameObject.SetActive(deleteMode);
                        });
                        break;
                    default:
                        Debug.LogError($"Unknown Toggle: {toggle.name}");
                        break;
                }
            }

            foreach (var tab in _dialogRoot.GetComponentsInChildren<HorizontalOrVerticalLayoutGroup>())
            {
                switch (tab.name)
                {
                    case "ReplayTab":
                        _replayTab = tab.gameObject;
                        break;
                    case "ManageTab":
                        _manageTab = tab.gameObject;
                        break;
                }
            }

            foreach (var button in _dialogRoot.GetComponentsInChildren<Button>())
            {
                switch (button.name)
                {
                    case "CloseButton":
                        _closeButton = button;
                        break;
                    case "StartButton":
                        _startButton = button;
                        break;
                    case "EditButton":
                        _editButton = button;
                        _editButton.onClick.AddListener(EditMetadata);
                        break;
                    case "DeleteButton":
                        _deleteButton = button;
                        _deleteButton.onClick.AddListener(DeleteData);
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }

            CreateCustomPropertyComponents();

            _metadataText = _dialogRoot.GetComponentsInChildren<Text>().First(x => x.name == "Metadata");
            _screenshotImage = _dialogRoot.GetComponentsInChildren<RawImage>().First(x => x.name == "Screenshot");
            _screenshotImage.texture = new Texture2D(0, 0);
            _detailContent = _metadataText.transform.parent.GetComponent<RectTransform>();

            _tabSelectDropdown.onValueChanged.Invoke(0); // Replay tab

            DrawYamlFileDropdown(testYamlEntities);
        }

        private void CreateCustomPropertyComponents()
        {
            if (_config.CustomProperties.Count == 0)
            {
                return;
            }

            var parent = _replayTab.GetComponentsInChildren<VerticalLayoutGroup>()
                .First(x => x.name == "CustomProperties");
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

            var replayTabRect = _replayTab.GetComponent<RectTransform>();
            var replayTabSize = replayTabRect.sizeDelta;
            replayTabRect.sizeDelta = new Vector2(replayTabSize.x, replayTabSize.y + height);

            var dialogBody = _dialogRoot.GetComponentsInChildren<VerticalLayoutGroup>()
                .First(x => x.name == "DialogBody");
            var dialogBodyRect = dialogBody.GetComponent<RectTransform>();
            var dialogBodySize = dialogBodyRect.sizeDelta;
            dialogBodyRect.sizeDelta = new Vector2(dialogBodySize.x, dialogBodySize.y + height);
        }

        private static GameObject CreateCustomInputField(Transform parent, string label, object defaultValue)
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

        private static GameObject CreateCustomToggle(Transform parent, string label, object defaultValue)
        {
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/CustomToggleCell");
            var go = Object.Instantiate(prefab, parent, false);
            go.name = label;

            var toggle = go.GetComponentInChildren<Toggle>();
            toggle.name = label;

            var text = toggle.GetComponentInChildren<Text>();
            text.text = label;

            var key = GetKeyFromLabel(label);
            var savedValue = defaultValue.ToString().ToLowerInvariant() == "true" ? 1 : 0;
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
                var yamlEntity = _yamlEntities[_yamlFileDropdown.value];

                _config.FilePath = yamlEntity.YamlFilePath;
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
                    _config.FastReplayActionCount = (int)(yamlEntity.ActionCount * (percent / 100f));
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

                completionSource.TrySetResult(ReplayDialogResult.Start);
            });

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


        private void DrawYamlFileDropdown(List<YamlEntity> testYamlEntities = null)
        {
            _yamlEntities = testYamlEntities ?? ReadYamlFiles(_config.DirectoryPath);
            if (_yamlEntities.Count == 0)
            {
                Debug.LogWarning($"No YAML files found.");
                _yamlFileDropdown.ClearOptions();
                _yamlFileDropdown.RefreshShownValue();
                _startButton!.interactable = false;
                _editButton!.interactable = false;
                _deleteButton!.interactable = false;
                return;
            }

            _yamlFileDropdown.ClearOptions();
            _yamlFileDropdown.AddOptions(_yamlEntities.Select(x => x.DisplayName).ToList());
            _yamlFileDropdown.RefreshShownValue();
            _yamlFileDropdown.onValueChanged.Invoke(0); // select latest file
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
            if (IsReplayTab)
            {
                return;
            }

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
                var bytes = File.ReadAllBytes(Path.GetFullPath(path));
                var texture = _screenshotImage.texture as Texture2D;
                texture.LoadImage(bytes); // load png as ARGB32 format

                var width = Math.Min(ScreenshotMaxWidth, texture!.width);
                var height = (texture.height / (float)texture.width) * width;
                _screenshotImage.rectTransform.sizeDelta = new Vector2(width, height);
                _screenshotImage.enabled = true;
            }

            _detailContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                _metadataText.preferredHeight +
                (_screenshotImage.isActiveAndEnabled ? _screenshotImage.rectTransform.sizeDelta.y : 0));

            var scrollRect = _detailContent.GetComponentInParent<ScrollRect>();
            scrollRect.verticalNormalizedPosition = 1.0f;
        }

        private async void EditMetadata()
        {
            try
            {
                _editButton.interactable = false;

                var yamlEntity = _yamlEntities[_yamlFileDropdown.value];
                var metadata = yamlEntity.Metadata;

                using var metaDialog = new MetadataDialog(metadata, _config);
                await metaDialog.ShowDialogAsync();

                // reload and redraw
                _yamlEntities = ReadYamlFiles(_config.DirectoryPath);
                _yamlFileDropdown.options[_yamlFileDropdown.value].text = metadata.Title;
                _yamlFileDropdown.RefreshShownValue();
                _yamlFileDropdown.onValueChanged.Invoke(_yamlFileDropdown.value);
            }
            catch (Exception e)
            {
                Debug.LogException(e); // This method is async void, so catch exceptions here.
            }
            finally
            {
                _editButton.interactable = true;
            }
        }

        private void DeleteData()
        {
            try
            {
                _deleteButton.interactable = false;

                if (File.Exists(_config.MetadataPath))
                {
                    Debug.Log($"Delete metadata, {_config.MetadataPath}");
                    File.Delete(_config.MetadataPath);
                }

                if (Directory.Exists(_config.ScreenshotDirectory))
                {
                    Debug.Log($"Delete screenshots, {_config.ScreenshotDirectory}");
                    Directory.Delete(_config.ScreenshotDirectory, true);
                }

                Debug.Log($"Delete captured data, {_config.FilePath}");
                File.Delete(_config.FilePath);

                // reload and redraw
                DrawYamlFileDropdown();
            }
            finally
            {
                if (_yamlEntities.Count > 0)
                {
                    _deleteButton.interactable = true;
                }
            }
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
                    PlayerPrefs.SetString(key, value.ToString());
                }
                else if (type == typeof(bool))
                {
                    PlayerPrefs.SetInt(key, value.ToString().ToLowerInvariant() == "true" ? 1 : 0);
                }
                else
                {
                    Debug.LogError($"Unsupported custom property type: {type}");
                }
            }

            PlayerPrefs.Save();
        }

        internal static void ClearPlayerPrefs(Config config = null)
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
                foreach (var key in config.CustomProperties.Keys.Select(GetKeyFromLabel))
                {
                    PlayerPrefs.DeleteKey(key);
                }
            }

            PlayerPrefs.Save();
        }
    }
}
