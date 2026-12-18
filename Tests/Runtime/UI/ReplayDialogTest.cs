// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/Design/Replay_ja.md
// Test-basis: docs/design/UserGuide/UsersGuideTemplate_ja.md

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    public class ReplayDialogTest
    {
        private static readonly GameObjectFinder s_finder = new(0.1D);
        private Config _config;

        private const string PlayerPrefsKeyPrefix = "ukai.ui.replaydialog.";
        private const string PlayerPrefsKeyTimeout = PlayerPrefsKeyPrefix + "timeout";
        private const string PlayerPrefsKeyFastReplay = PlayerPrefsKeyPrefix + "fast-replay";
        private const string PlayerPrefsKeyFastReplayPercent = PlayerPrefsKeyPrefix + "fast-replay-percent";
        private const string PlayerPrefsKeyFastReplayTimeScale = PlayerPrefsKeyPrefix + "fast-replay-timescale";
        private const string TestDirectoryPath = "/Path/To/YAML/";

        private static IEnumerable<YamlEntity> TestYamlEntities()
        {
            yield return new YamlEntity(TestDirectoryPath + "123.yaml", null!, null!);
            yield return new YamlEntity(TestDirectoryPath + "456.yaml", null!, null!);
            yield return new YamlEntity(TestDirectoryPath + "789.yaml", null!, null!);
        }

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            ReplayDialog.ClearPlayerPrefs();
            _config = new Config { CaptureDataDirectory = TestDirectoryPath };
        }

        [TearDown]
        public void TearDown()
        {
            ReplayDialog.ClearPlayerPrefs(_config);
            UkaiCanvas.DisposeInstance();
        }

        private static async UniTask Click(string name)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);
        }

        private static async UniTask Toggle(string name, bool isOn)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Toggle), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var toggleOperator = new UguiToggleOperator();
            await toggleOperator.OperateAsync(finderResult.GameObject, isOn, finderResult.RaycastResult,
                CancellationToken.None);
        }

        private static async UniTask TextInput(string name, string value)
        {
            var matcher = new ComponentMatcher(componentType: typeof(InputField), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var inputOperator = new UguiTextInputOperator();
            await inputOperator.OperateAsync(finderResult.GameObject, value, CancellationToken.None);
        }

        private static int? GetIntFromPlayerPrefs(string key)
        {
            if (PlayerPrefs.HasKey(key))
            {
                return PlayerPrefs.GetInt(key, int.MinValue);
            }

            return null;
        }

        private static void WriteIntToPlayerPrefs(string key, int? value)
        {
            if (value == null)
            {
                PlayerPrefs.DeleteKey(key);
            }
            else
            {
                PlayerPrefs.SetInt(key, value.Value);
            }

            PlayerPrefs.Save();
        }

        private static string? GetStringFromPlayerPrefs(string key)
        {
            if (PlayerPrefs.HasKey(key))
            {
                return PlayerPrefs.GetString(key, null);
            }

            return null;
        }

        private static void WriteStringToPlayerPrefs(string key, string? value)
        {
            if (value == null)
            {
                PlayerPrefs.DeleteKey(key);
            }
            else
            {
                PlayerPrefs.SetString(key, value);
            }

            PlayerPrefs.Save();
        }

        private static async Task<string> CreateBaseDirectoryWithDownloadedEntries(int count)
        {
            var baseDirectory = Path.Combine(Path.GetDirectoryName(PathHelper.CreateTemporaryFilePath("yaml"))!,
                "base-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(baseDirectory, "device-a"));
            for (var i = 0; i < count; i++)
            {
                await File.WriteAllTextAsync(Path.Combine(baseDirectory, "device-a", $"2026010100000000{i}.yaml"),
                    "---\n!NoteAction\n");
            }

            return baseDirectory;
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCloseButton_ReturnsClose()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            var resultTask = sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("CloseButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ReplayDialogResult.Close));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCloseButton_NotSaveToPlayerPrefs()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FinderTimeout", "123");
            await Click("CloseButton");

            Assert.That(GetIntFromPlayerPrefs(PlayerPrefsKeyTimeout), Is.Null);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickStartButton_ReturnsStart()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            var resultTask = sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("StartButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ReplayDialogResult.Start));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_NotInputFinderTimeout_SetDefaultValue()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("StartButton");

            Assert.That(_config.TimeoutSeconds, Is.EqualTo(10.0f));
            Assert.That(GetIntFromPlayerPrefs(PlayerPrefsKeyTimeout), Is.EqualTo(10));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_SetDefaultToConfig_UseSetValue()
        {
            _config.TimeoutSeconds = 2f;

            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("StartButton");

            Assert.That(_config.TimeoutSeconds, Is.EqualTo(2.0f));
            Assert.That(GetIntFromPlayerPrefs(PlayerPrefsKeyTimeout), Is.EqualTo(2));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_InputFinderTimeout_SetInputValue()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FinderTimeout", "3");
            await Click("StartButton");

            Assert.That(_config.TimeoutSeconds, Is.EqualTo(3.0f));
            Assert.That(GetIntFromPlayerPrefs(PlayerPrefsKeyTimeout), Is.EqualTo(3));
        }

        [TestCase(0, TestDirectoryPath + "123.yaml")]
        [TestCase(1, TestDirectoryPath + "456.yaml")]
        [TestCase(2, TestDirectoryPath + "789.yaml")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_SelectYamlFile(int index, string yamlFilePath)
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var matcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "YamlFile");
            var finderResult = await s_finder.FindByMatcherAsync(matcher);
            var dropdown = finderResult.GameObject.GetComponent<Dropdown>();
            dropdown.value = index;

            await Click("StartButton");

            Assert.That(_config.FilePath, Is.EqualTo(yamlFilePath));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_SelectProgressAnchor([Values] DelayMode delayMode)
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var matcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "DelayMode");
            var finderResult = await s_finder.FindByMatcherAsync(matcher);
            var dropdown = finderResult.GameObject.GetComponent<Dropdown>();
            dropdown.value = (int)delayMode;

            await Click("StartButton");

            Assert.That(_config.DelayMode, Is.EqualTo(delayMode));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_EmptyFinderTimeout_GetDefaultValue()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FinderTimeout", string.Empty);
            await Click("StartButton");

            Assert.That(_config.TimeoutSeconds, Is.EqualTo(10));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_InputFinderTimeout_GetInputValue()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FinderTimeout", "567");
            await Click("StartButton");

            Assert.That(_config.TimeoutSeconds, Is.EqualTo(567));
        }

        [TestCase(null, false, false)]
        [TestCase(null, true, true)]
        [TestCase(0, false, false)]
        [TestCase(0, true, false)]
        [TestCase(1, false, true)]
        [TestCase(1, true, true)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_WithCustomBoolProperty_ShowToggle(int? savedValue, bool defaultValue,
            bool expected)
        {
            const string Label = "Custom bool prop";
            const string Key = PlayerPrefsKeyPrefix + "custom-bool-prop";
            WriteIntToPlayerPrefs(Key, savedValue);

            _config.CustomProperties.Add(Label, (typeof(bool), defaultValue));
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var matcher = new ComponentMatcher(typeof(Toggle), Label);
            var result = await s_finder.FindByMatcherAsync(matcher);
            var toggle = result.GameObject.GetComponent<Toggle>();
            Assert.That(toggle.isOn, Is.EqualTo(expected));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveCustomPropertiesToConfig_WithCustomBoolProperty_SetValueToConfig([Values] bool isOn)
        {
            const string Label = "Custom bool prop";
            const string Key = PlayerPrefsKeyPrefix + "custom-bool-prop";
            WriteIntToPlayerPrefs(Key, null);

            _config.CustomProperties.Add(Label, (typeof(bool), !isOn));
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Toggle(Label, isOn);
            await Click("StartButton");

            var (_, actual) = _config.CustomProperties[Label];
            Assert.That(actual, Is.EqualTo(isOn));
        }

        [TestCase(false, 0)]
        [TestCase(true, 1)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveSettings_WithCustomBoolProperty_SetValueToPlayerPrefs(bool isOn, int expected)
        {
            const string Label = "Custom bool prop";
            const string Key = PlayerPrefsKeyPrefix + "custom-bool-prop";
            WriteIntToPlayerPrefs(Key, null);

            _config.CustomProperties.Add(Label, (typeof(bool), !isOn));
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Toggle(Label, isOn);
            await Click("StartButton");

            var actual = GetIntFromPlayerPrefs(Key);
            Assert.That(actual, Is.EqualTo(expected));
        }

        [TestCase(null, "foo", "foo")]
        [TestCase("bar", "foo", "bar")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_WithCustomStringProperty_ShowToggle(string? savedValue, string defaultValue,
            string expected)
        {
            const string Label = "Custom string prop";
            const string Key = PlayerPrefsKeyPrefix + "custom-string-prop";
            WriteStringToPlayerPrefs(Key, savedValue);

            _config.CustomProperties.Add(Label, (typeof(string), defaultValue));
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var matcher = new ComponentMatcher(typeof(InputField), Label);
            var result = await s_finder.FindByMatcherAsync(matcher);
            var inputField = result.GameObject.GetComponent<InputField>();
            Assert.That(inputField.text, Is.EqualTo(expected));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveCustomPropertiesToConfig_WithCustomStringProperty_SetValueToConfig()
        {
            const string Label = "Custom string prop";
            const string Key = PlayerPrefsKeyPrefix + "custom-string-prop";
            const string InputValue = "input value";
            WriteStringToPlayerPrefs(Key, null);

            _config.CustomProperties.Add(Label, (typeof(string), string.Empty));
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput(Label, InputValue);
            await Click("StartButton");

            var (_, actual) = _config.CustomProperties[Label];
            Assert.That(actual, Is.EqualTo(InputValue));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_ConfigFilePathMatchesEntry_Preselected()
        {
            // Arrange: set config.FilePath to the second test entity
            _config.FilePath = TestDirectoryPath + "456.yaml";
            _config.CaptureDataDirectory = TestDirectoryPath;

            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var matcher = new ComponentMatcher(typeof(Dropdown), "YamlFile");
            var result = await s_finder.FindByMatcherAsync(matcher);
            var dropdown = result.GameObject.GetComponent<Dropdown>();
            // index 1 corresponds to "456.yaml"
            Assert.That(dropdown.value, Is.EqualTo(1), "Entry matching config.FilePath should be preselected");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_ConfigFilePathNoMatch_SelectsFirstEntry()
        {
            // When FilePath has no matching entry, the first entry (index 0) should be selected
            _config.FilePath = TestDirectoryPath + "nonexistent.yaml";
            _config.CaptureDataDirectory = TestDirectoryPath;

            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var matcher = new ComponentMatcher(typeof(Dropdown), "YamlFile");
            var result = await s_finder.FindByMatcherAsync(matcher);
            var dropdown = result.GameObject.GetComponent<Dropdown>();
            Assert.That(dropdown.value, Is.EqualTo(0),
                "First entry should be selected when config.FilePath has no matching entry");

            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickEditMetadataButton_ReturnsEditMetadataAndSetsFilePath()
        {
            _config.CaptureDataDirectory = TestDirectoryPath;
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            var resultTask = sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("EditMetadataButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ReplayDialogResult.EditMetadata));
            Assert.That(_config.FilePath, Is.EqualTo(TestDirectoryPath + "123.yaml"));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickEditMetadataButton_SavesSettingsToConfigAndPlayerPrefs()
        {
            _config.CaptureDataDirectory = TestDirectoryPath;
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FinderTimeout", "42");
            await Click("EditMetadataButton");

            Assert.That(_config.TimeoutSeconds, Is.EqualTo(42f), "Config should be updated on EditMetadata");
            Assert.That(GetIntFromPlayerPrefs(PlayerPrefsKeyTimeout), Is.EqualTo(42),
                "PlayerPrefs should be saved on EditMetadata");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_HasNoManageControls()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            // Device, TabSelect, DeleteMode, EditButton, DeleteButton belong to ManageDialog only
            var finder = new GameObjectFinder(0.1D);
            foreach (var (componentType, name) in new[]
                     {
                         (typeof(Dropdown), "Device"),
                         (typeof(Dropdown), "TabSelect"),
                         (typeof(Toggle), "DeleteMode"),
                         (typeof(Button), "EditButton"),
                         (typeof(Button), "DeleteButton"),
                     })
            {
                var matcher = new ComponentMatcher(componentType: componentType, name: name);
                try
                {
                    var result = await finder.FindByMatcherAsync(matcher, reachable: false);
                    Assert.That(result.GameObject, Is.Null, $"'{name}' should not exist in slimmed ReplayDialog");
                }
                catch (TimeoutException)
                {
                    // expected: this control no longer exists in ReplayDialog
                }
            }
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveSettings_WithCustomStringProperty_SetValueToPlayerPrefs()
        {
            const string Label = "Custom string prop";
            const string Key = PlayerPrefsKeyPrefix + "custom-string-prop";
            const string InputValue = "input value 2";
            WriteStringToPlayerPrefs(Key, null);

            _config.CustomProperties.Add(Label, (typeof(string), null));
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput(Label, InputValue);
            await Click("StartButton");

            var actual = GetStringFromPlayerPrefs(Key);
            Assert.That(actual, Is.EqualTo(InputValue));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_DialogActionsContainsOnlyCloseAndStart()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var dialogActionsResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(HorizontalLayoutGroup), "DialogActions"), reachable: false);
            var dialogActionsGo = dialogActionsResult.GameObject;

            var buttons = dialogActionsGo.GetComponentsInChildren<Button>(false);
            var buttonNames = buttons.Select(b => b.gameObject.name).ToArray();

            Assert.That(buttonNames, Has.Length.EqualTo(2), "DialogActions should contain exactly 2 buttons");
            Assert.That(buttonNames, Does.Contain("CloseButton"), "CloseButton must be in DialogActions");
            Assert.That(buttonNames, Does.Contain("StartButton"), "StartButton must be in DialogActions");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_EditMetadataButtonIsNotChildOfDialogActions()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var dialogActionsResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(HorizontalLayoutGroup), "DialogActions"), reachable: false);
            var dialogActionsGo = dialogActionsResult.GameObject;

            var editMetaResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "EditMetadataButton"), reachable: false);
            var editMetaGo = editMetaResult.GameObject;

            Assert.That(editMetaGo.transform.IsChildOf(dialogActionsGo.transform), Is.False,
                "EditMetadataButton should not be a descendant of DialogActions");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: Edit Metadata button rendered directly below the YAML-file dropdown and right-aligned; bottom row holds only Close and Start; no overlap; text/background contrast")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersEditMetadataButtonBelowDropdownRightAligned()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();
        }

        // --- Source dropdown ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SourceDropdownDefaultMyDevice_ListsMyDeviceEntries()
        {
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var sourceMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "Source");
            var sourceResult = await s_finder.FindByMatcherAsync(sourceMatcher);
            var sourceDropdown = sourceResult.GameObject.GetComponent<Dropdown>();
            Assert.That(sourceDropdown.value, Is.EqualTo(0), "MyDevice source should be selected by default");

            var yamlFileMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "YamlFile");
            var yamlFileResult = await s_finder.FindByMatcherAsync(yamlFileMatcher);
            var yamlFileDropdown = yamlFileResult.GameObject.GetComponent<Dropdown>();

            Assert.That(yamlFileDropdown.options, Has.Count.EqualTo(3),
                "MyDevice source should list the 3 test entries");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SourceDropdownDownload_ListsDownloadedEntries()
        {
            var originalBaseDirectory = Config.BaseDirectory;
            try
            {
                var baseDirectory = Path.Combine(Path.GetDirectoryName(PathHelper.CreateTemporaryFilePath("yaml"))!,
                    "base-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path.Combine(baseDirectory, "device-a"));
                await File.WriteAllTextAsync(Path.Combine(baseDirectory, "device-a", "20260101000000000.yaml"),
                    "---\n!NoteAction\n");
                Config.BaseDirectory = baseDirectory;

                using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
                sut.ShowDialogAsync().Forget();
                await Awaitable.NextFrameAsync();

                var sourceMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "Source");
                var sourceResult = await s_finder.FindByMatcherAsync(sourceMatcher);
                var sourceDropdown = sourceResult.GameObject.GetComponent<Dropdown>();
                sourceDropdown.value = 1; // Download
                await Awaitable.NextFrameAsync();

                var yamlFileMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "YamlFile");
                var yamlFileResult = await s_finder.FindByMatcherAsync(yamlFileMatcher);
                var yamlFileDropdown = yamlFileResult.GameObject.GetComponent<Dropdown>();

                Assert.That(yamlFileDropdown.options, Has.Count.EqualTo(1),
                    "Download source should list the downloaded entry");

                // teardown
                await Click("CloseButton");
            }
            finally
            {
                Config.BaseDirectory = originalBaseDirectory;
            }
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SwitchBackToMyDeviceFromDownloadWithNoEntriesAndSelectEntry_StartButtonIsInteractable()
        {
            var originalBaseDirectory = Config.BaseDirectory;
            try
            {
                var baseDirectory = Path.Combine(Path.GetDirectoryName(PathHelper.CreateTemporaryFilePath("yaml"))!,
                    "base-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(baseDirectory);
                Config.BaseDirectory = baseDirectory;

                using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
                sut.ShowDialogAsync().Forget();
                await Awaitable.NextFrameAsync();

                var sourceMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "Source");
                var sourceResult = await s_finder.FindByMatcherAsync(sourceMatcher);
                var sourceDropdown = sourceResult.GameObject.GetComponent<Dropdown>();
                sourceDropdown.value = 1; // Download
                await Awaitable.NextFrameAsync();
                sourceDropdown.value = 0; // MyDevice
                await Awaitable.NextFrameAsync();

                var yamlFileMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "YamlFile");
                var yamlFileResult = await s_finder.FindByMatcherAsync(yamlFileMatcher);
                var yamlFileDropdown = yamlFileResult.GameObject.GetComponent<Dropdown>();
                yamlFileDropdown.value = 1;
                await Awaitable.NextFrameAsync();

                var startButtonMatcher = new ComponentMatcher(componentType: typeof(Button), name: "StartButton");
                var startButtonResult = await s_finder.FindByMatcherAsync(startButtonMatcher);
                var startButton = startButtonResult.GameObject.GetComponent<Button>();

                Assert.That(yamlFileDropdown.options, Has.Count.EqualTo(3), "YamlFile lists the MyDevice entries");
                Assert.That(startButton.interactable, Is.True, "Start button is interactable");

                // teardown
                await Click("CloseButton");
            }
            finally
            {
                Config.BaseDirectory = originalBaseDirectory;
            }
        }

        [TestCase(3, 0, (int)YamlFileSource.MyDevice, (int)YamlFileSource.Download)]
        [TestCase(0, 1, (int)YamlFileSource.Download, (int)YamlFileSource.MyDevice)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SwitchToSourceWithNoEntries_StartButtonIsNotInteractable(
            int myDeviceEntryCount, int downloadEntryCount, int from, int to)
        {
            var originalBaseDirectory = Config.BaseDirectory;
            try
            {
                Config.BaseDirectory = await CreateBaseDirectoryWithDownloadedEntries(downloadEntryCount);

                using var sut = new ReplayDialog(_config, TestYamlEntities().Take(myDeviceEntryCount).ToList());
                sut.ShowDialogAsync().Forget();
                await Awaitable.NextFrameAsync();

                var sourceMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "Source");
                var sourceResult = await s_finder.FindByMatcherAsync(sourceMatcher);
                var sourceDropdown = sourceResult.GameObject.GetComponent<Dropdown>();
                sourceDropdown.value = from;
                await Awaitable.NextFrameAsync();
                sourceDropdown.value = to;
                await Awaitable.NextFrameAsync();

                var yamlFileMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "YamlFile");
                var yamlFileResult = await s_finder.FindByMatcherAsync(yamlFileMatcher);
                var yamlFileDropdown = yamlFileResult.GameObject.GetComponent<Dropdown>();
                var startButton = await ListViewTestUtils.FindButtonAsync("StartButton");

                Assert.That(yamlFileDropdown.options, Is.Empty, "YamlFile has no options");
                Assert.That(startButton.interactable, Is.False, "Start button is not interactable");

                // teardown
                await Click("CloseButton");
            }
            finally
            {
                Config.BaseDirectory = originalBaseDirectory;
            }
        }

        [TestCase((int)YamlFileSource.MyDevice, (int)YamlFileSource.Download, 1)]
        [TestCase((int)YamlFileSource.Download, (int)YamlFileSource.MyDevice, 3)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SwitchToSourceWithEntriesAndSelectEntry_StartButtonIsInteractable(
            int from, int to, int expectedOptionCount)
        {
            var originalBaseDirectory = Config.BaseDirectory;
            try
            {
                Config.BaseDirectory = await CreateBaseDirectoryWithDownloadedEntries(1);

                using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
                sut.ShowDialogAsync().Forget();
                await Awaitable.NextFrameAsync();

                var sourceMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "Source");
                var sourceResult = await s_finder.FindByMatcherAsync(sourceMatcher);
                var sourceDropdown = sourceResult.GameObject.GetComponent<Dropdown>();
                sourceDropdown.value = from;
                await Awaitable.NextFrameAsync();
                sourceDropdown.value = to;
                await Awaitable.NextFrameAsync();

                var yamlFileMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "YamlFile");
                var yamlFileResult = await s_finder.FindByMatcherAsync(yamlFileMatcher);
                var yamlFileDropdown = yamlFileResult.GameObject.GetComponent<Dropdown>();
                yamlFileDropdown.value = 0;
                await Awaitable.NextFrameAsync();

                var startButton = await ListViewTestUtils.FindButtonAsync("StartButton");

                Assert.That(yamlFileDropdown.options, Has.Count.EqualTo(expectedOptionCount),
                    "YamlFile lists the destination source's entries");
                Assert.That(startButton.interactable, Is.True, "Start button is interactable");

                // teardown
                await Click("CloseButton");
            }
            finally
            {
                Config.BaseDirectory = originalBaseDirectory;
            }
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SourceSelection_IsNotPersistedToPlayerPrefs()
        {
            const string PlayerPrefsKeySource = PlayerPrefsKeyPrefix + "source";
            PlayerPrefs.DeleteKey(PlayerPrefsKeySource);
            PlayerPrefs.Save();

            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var sourceMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "Source");
            var sourceResult = await s_finder.FindByMatcherAsync(sourceMatcher);
            var sourceDropdown = sourceResult.GameObject.GetComponent<Dropdown>();
            sourceDropdown.value = 1; // Download
            await Awaitable.NextFrameAsync();

            await Click("EditMetadataButton");
            await Awaitable.NextFrameAsync();

            Assert.That(PlayerPrefs.HasKey(PlayerPrefsKeySource), Is.False, "Source selection must not be persisted");
        }

        // --- Fast-replay ---

        private static async UniTask<Dropdown> FindDelayModeDropdown()
        {
            var result = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Dropdown), "DelayMode"));
            return result.GameObject.GetComponent<Dropdown>();
        }

        private static async UniTask<(Toggle, InputField, InputField)> FindFastReplayControls()
        {
            var toggle = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Toggle), "FastReplayEnabled"));
            var percent = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(InputField), "FastReplayPercent"));
            var timeScale = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(InputField), "FastReplayTimeScale"));
            return (toggle.GameObject.GetComponent<Toggle>(), percent.GameObject.GetComponent<InputField>(),
                timeScale.GameObject.GetComponent<InputField>());
        }

        private async UniTask<ReplayDialog> ShowDialog(DelayMode delayMode, bool fastReplay)
        {
            _config.DelayMode = delayMode;
            _config.FastReplay = fastReplay;
            var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();
            // Not annotated with [MustDisposeResource]: the package uses no JetBrains.Annotations, and every caller disposes with `using var`.
            // ReSharper disable once NotDisposedResourceIsReturned
            return sut;
        }

        private static async UniTask SelectDelayMode(DelayMode delayMode)
        {
            var dropdown = await FindDelayModeDropdown();
            dropdown.value = (int)delayMode;
            await Awaitable.NextFrameAsync();
        }

        private static async UniTask AssertFastReplayToggleInteractable()
        {
            var (toggle, _, _) = await FindFastReplayControls();
            Assert.That(toggle.interactable, Is.True);
        }

        private static async UniTask AssertPercentAndSpeedInteractable(bool expected)
        {
            var (_, percent, timeScale) = await FindFastReplayControls();
            Assert.That(percent.interactable, Is.EqualTo(expected), "percent");
            Assert.That(timeScale.interactable, Is.EqualTo(expected), "speed");
        }

        private static async UniTask AssertFastReplayControls(bool isOn)
        {
            var (toggle, percent, timeScale) = await FindFastReplayControls();
            Assert.That(toggle.isOn, Is.EqualTo(isOn), "toggle isOn");
            Assert.That(toggle.interactable, Is.True, "toggle interactable");
            Assert.That(percent.interactable, Is.EqualTo(isOn), "percent");
            Assert.That(timeScale.interactable, Is.EqualTo(isOn), "speed");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task FastReplayToggleOffAndTurnToggleOn_PercentAndSpeedAreInteractable(
            [Values] DelayMode delayMode)
        {
            using var sut = await ShowDialog(delayMode, fastReplay: false);

            await Toggle("FastReplayEnabled", true);

            await AssertFastReplayControls(isOn: true);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task FastReplayToggleOnAndTurnToggleOff_PercentAndSpeedAreNotInteractable(
            [Values] DelayMode delayMode)
        {
            using var sut = await ShowDialog(delayMode, fastReplay: true);

            await Toggle("FastReplayEnabled", false);

            await AssertFastReplayControls(isOn: false);
        }

        [TestCase(DelayMode.NoDelay, DelayMode.DelayByFrameCount)]
        [TestCase(DelayMode.NoDelay, DelayMode.DelayByTimestamp)]
        [TestCase(DelayMode.DelayByFrameCount, DelayMode.NoDelay)]
        [TestCase(DelayMode.DelayByFrameCount, DelayMode.DelayByTimestamp)]
        [TestCase(DelayMode.DelayByTimestamp, DelayMode.NoDelay)]
        [TestCase(DelayMode.DelayByTimestamp, DelayMode.DelayByFrameCount)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task FastReplayToggleOnAndSelectDelayMode_FastReplayControlsAreInteractable(
            DelayMode from, DelayMode to)
        {
            using var sut = await ShowDialog(from, fastReplay: true);

            await SelectDelayMode(to);

            await AssertFastReplayControls(isOn: true);
        }

        [TestCase(DelayMode.NoDelay, DelayMode.DelayByFrameCount)]
        [TestCase(DelayMode.NoDelay, DelayMode.DelayByTimestamp)]
        [TestCase(DelayMode.DelayByFrameCount, DelayMode.NoDelay)]
        [TestCase(DelayMode.DelayByFrameCount, DelayMode.DelayByTimestamp)]
        [TestCase(DelayMode.DelayByTimestamp, DelayMode.NoDelay)]
        [TestCase(DelayMode.DelayByTimestamp, DelayMode.DelayByFrameCount)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task FastReplayToggleOffAndSelectDelayMode_PercentAndSpeedAreNotInteractable(
            DelayMode from, DelayMode to)
        {
            using var sut = await ShowDialog(from, fastReplay: false);

            await SelectDelayMode(to);

            await AssertFastReplayControls(isOn: false);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_FastReplayToggleIsInteractable()
        {
            using var sut = await ShowDialog(default, fastReplay: false);

            await AssertFastReplayToggleInteractable();
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InitialFastReplayOn_PercentAndSpeedAreInteractable()
        {
            using var sut = await ShowDialog(default, fastReplay: true);

            await AssertPercentAndSpeedInteractable(true);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InitialFastReplayOff_PercentAndSpeedAreNotInteractable()
        {
            using var sut = await ShowDialog(default, fastReplay: false);

            await AssertPercentAndSpeedInteractable(false);
        }

        [TestCase("StartButton")]
        [TestCase("EditMetadataButton")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TurnFastReplayToggleOnAndClickStartOrEditMetadata_ConfigFastReplayIsTrue(string button)
        {
            using var sut = await ShowDialog(default, fastReplay: false);
            await Toggle("FastReplayEnabled", true);

            await Click(button);

            Assert.That(_config.FastReplay, Is.True);
        }

        [TestCase("StartButton")]
        [TestCase("EditMetadataButton")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TurnFastReplayToggleOffAndClickStartOrEditMetadata_ConfigFastReplayIsFalse(string button)
        {
            using var sut = await ShowDialog(default, fastReplay: true);
            await Toggle("FastReplayEnabled", false);

            await Click(button);

            Assert.That(_config.FastReplay, Is.False);
        }

        [Test]
        [Pairwise]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_InputsDoNotAffectFastReplayToggleInteractable(
            [Values] DelayMode delayMode,
            [Values] bool fastReplay)
        {
            using var sut = await ShowDialog(delayMode, fastReplay);

            await AssertFastReplayToggleInteractable();
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InitialFastReplayOn_InputsOtherThanFastReplayDoNotAffectPercentAndSpeedInteractable(
            [Values] DelayMode delayMode)
        {
            using var sut = await ShowDialog(delayMode, fastReplay: true);

            await AssertPercentAndSpeedInteractable(true);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InitialFastReplayOff_InputsOtherThanFastReplayDoNotAffectPercentAndSpeedInteractable(
            [Values] DelayMode delayMode)
        {
            using var sut = await ShowDialog(delayMode, fastReplay: false);

            await AssertPercentAndSpeedInteractable(false);
        }

        [Test]
        [Pairwise]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            TurnFastReplayToggleOnAndClickStartOrEditMetadata_InputsOtherThanFastReplayToggleDoNotAffectConfigFastReplay(
                [Values] DelayMode delayMode,
                [Values("StartButton", "EditMetadataButton")]
                string button)
        {
            using var sut = await ShowDialog(delayMode, fastReplay: false);
            await Toggle("FastReplayEnabled", true);

            await Click(button);

            Assert.That(_config.FastReplay, Is.True);
        }

        [Test]
        [Pairwise]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            TurnFastReplayToggleOffAndClickStartOrEditMetadata_InputsOtherThanFastReplayToggleDoNotAffectConfigFastReplay(
                [Values] DelayMode delayMode,
                [Values("StartButton", "EditMetadataButton")]
                string button)
        {
            using var sut = await ShowDialog(delayMode, fastReplay: true);
            await Toggle("FastReplayEnabled", false);

            await Click(button);

            Assert.That(_config.FastReplay, Is.False);
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: rows render top to bottom in this order: Delay Mode, Fast-replay, Finder Timeout, the custom property, Troubleshooting; rows do not overlap and are not clipped")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownWithCustomProperty_RendersFastReplayRowAboveFinderTimeoutRow()
        {
            _config.CustomProperties.Add("Custom bool prop", (typeof(bool), false));
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();
        }

        // --- UseTimeScale ---

        private static async UniTask<bool> IsDisplayed(Type componentType, string name)
        {
            try
            {
                await s_finder.FindByMatcherAsync(new ComponentMatcher(componentType, name));
                return true;
            }
            catch (TimeoutException)
            {
                return false;
            }
        }

        private static async UniTask AssertFastReplayRowDisplayed(bool expected)
        {
            Assert.That(await IsDisplayed(typeof(Toggle), "FastReplayEnabled"), Is.EqualTo(expected), "toggle");
            Assert.That(await IsDisplayed(typeof(InputField), "FastReplayPercent"), Is.EqualTo(expected), "percent");
            Assert.That(await IsDisplayed(typeof(InputField), "FastReplayTimeScale"), Is.EqualTo(expected), "speed");
        }

        private async UniTask<ReplayDialog> ShowDialogWithUseTimeScale(bool useTimeScale,
            DelayMode delayMode = default, bool savedFastReplay = false)
        {
            _config.UseTimeScale = useTimeScale;
            _config.DelayMode = delayMode;
            WriteIntToPlayerPrefs(PlayerPrefsKeyFastReplay, Convert.ToInt32(savedFastReplay));
            var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();
            // ReSharper disable once NotDisposedResourceIsReturned
            return sut;
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UseTimeScaleFalse_FastReplayRowIsNotDisplayed()
        {
            using var sut = await ShowDialogWithUseTimeScale(false);

            await AssertFastReplayRowDisplayed(false);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UseTimeScaleTrue_FastReplayRowIsDisplayed()
        {
            using var sut = await ShowDialogWithUseTimeScale(true);

            await AssertFastReplayRowDisplayed(true);
        }

        [Test]
        [Pairwise]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UseTimeScaleFalse_InputsOtherThanUseTimeScaleDoNotAffectFastReplayRowVisibility(
            [Values] DelayMode delayMode,
            [Values] bool savedFastReplay)
        {
            using var sut = await ShowDialogWithUseTimeScale(false, delayMode, savedFastReplay);

            await AssertFastReplayRowDisplayed(false);
        }

        [Test]
        [Pairwise]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UseTimeScaleTrue_InputsOtherThanUseTimeScaleDoNotAffectFastReplayRowVisibility(
            [Values] DelayMode delayMode,
            [Values] bool savedFastReplay)
        {
            using var sut = await ShowDialogWithUseTimeScale(true, delayMode, savedFastReplay);

            await AssertFastReplayRowDisplayed(true);
        }

        // StubDelayedNoteAction, not NoteAction: the Delayer does not wait before a NoteAction, so the replay
        // would pass the fast-replay period within StartReplayAsync's synchronous part, before the test can
        // observe Time.timeScale. The metadata gives the action count that the fast-replay percent applies to.
        private static YamlEntity CreateYamlEntityWithTwoDelayedActionsOneSecondApart()
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(yamlPath, @"---
!StubDelayedNoteAction
notes: first
frameCount: 1
unscaledTime: 1.0
screenshot: null
---
!StubDelayedNoteAction
notes: second
frameCount: 2
unscaledTime: 2.0
screenshot: null
");
            var metaPath = Config.GetMetadataPath(yamlPath);
            File.WriteAllText(metaPath, "!Metadata\nactionCount: 2\n");
            return new YamlEntity(yamlPath, metaPath, new Config());
        }

        private static async Task<List<float>> ReplayAndObserveTimeScaleAsync(Config config)
        {
            var task = ReplayController.Instance.StartReplayAsync(config);
            var observed = new List<float> { Time.timeScale };
            while (!task.IsCompleted)
            {
                await UniTask.Yield();
                observed.Add(Time.timeScale);
            }

            await task;
            observed.Add(Time.timeScale);
            return observed;
        }

        [Test]
        [Category("Acceptance")]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UseTimeScaleFalseAndFastReplaySavedOnAndClickStart_TimeScaleIsUnchangedDuringReplay()
        {
            _config.UseTimeScale = false;
            _config.ShowActionSequenceWindow = false;
            _config.ReplayableTypes.Add(typeof(StubDelayedNoteAction));
            WriteIntToPlayerPrefs(PlayerPrefsKeyFastReplay, 1);
            WriteIntToPlayerPrefs(PlayerPrefsKeyFastReplayPercent, 90);
            WriteIntToPlayerPrefs(PlayerPrefsKeyFastReplayTimeScale, 2);
            using var sut = new ReplayDialog(_config,
                new List<YamlEntity> { CreateYamlEntityWithTwoDelayedActionsOneSecondApart() });
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();
            await Click("StartButton");

            var actual = await ReplayAndObserveTimeScaleAsync(_config);

            Assert.That(actual, Is.All.EqualTo(1.0f));
        }
    }
}
