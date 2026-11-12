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
using Ukai.TestUtils;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    [FocusGameView]
    public class ReplayDialogTest
    {
        private static readonly GameObjectFinder s_finder = new(0.1D);
        private Config _config;

        private const string PlayerPrefsKeyPrefix = "ukai.ui.replaydialog.";
        private const string PlayerPrefsKeyTimeout = PlayerPrefsKeyPrefix + "timeout";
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
            _config = new Config { DirectoryPath = TestDirectoryPath };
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
            _config.DirectoryPath = TestDirectoryPath;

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
            _config.DirectoryPath = TestDirectoryPath;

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
            _config.DirectoryPath = TestDirectoryPath;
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
            _config.DirectoryPath = TestDirectoryPath;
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
            return sut;
        }

        private static async UniTask SelectDelayMode(DelayMode delayMode)
        {
            var dropdown = await FindDelayModeDropdown();
            dropdown.value = (int)delayMode;
            await Awaitable.NextFrameAsync();
        }

        private static void AssertFastReplayControlsInteractable(Toggle toggle, InputField percent,
            InputField timeScale, bool expected)
        {
            Assert.That(toggle.interactable, Is.EqualTo(expected), "toggle");
            AssertPercentAndSpeedInteractable(percent, timeScale, expected);
        }

        private static void AssertPercentAndSpeedInteractable(InputField percent, InputField timeScale, bool expected)
        {
            Assert.That(percent.interactable, Is.EqualTo(expected), "percent");
            Assert.That(timeScale.interactable, Is.EqualTo(expected), "speed");
        }

        [TestCase(DelayMode.NoDelay)]
        [TestCase(DelayMode.DelayByTimestamp)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InitialDelayModeIsNoDelayOrDelayByTimestampAndFastReplayOn_FastReplayControlsAreInteractable(
            DelayMode delayMode)
        {
            using var sut = await ShowDialog(delayMode, fastReplay: true);

            var (toggle, percent, timeScale) = await FindFastReplayControls();

            AssertFastReplayControlsInteractable(toggle, percent, timeScale, true);
        }

        [TestCase(DelayMode.NoDelay)]
        [TestCase(DelayMode.DelayByTimestamp)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InitialDelayModeIsNoDelayOrDelayByTimestampAndFastReplayOff_PercentAndSpeedAreNotInteractable(
            DelayMode delayMode)
        {
            using var sut = await ShowDialog(delayMode, fastReplay: false);

            var (_, percent, timeScale) = await FindFastReplayControls();

            AssertPercentAndSpeedInteractable(percent, timeScale, false);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InitialDelayModeIsDelayByFrameCount_FastReplayControlsAreNotInteractable()
        {
            _config.DelayMode = DelayMode.DelayByFrameCount;
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var (toggle, percent, timeScale) = await FindFastReplayControls();

            Assert.That(toggle.interactable, Is.False, "toggle");
            Assert.That(percent.interactable, Is.False, "percent");
            Assert.That(timeScale.interactable, Is.False, "speed");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InitialDelayModeIsDelayByFrameCount_InputsOtherThanDelayModeDoNotAffectFastReplayControlsInteractable(
            [Values] bool fastReplay)
        {
            using var sut = await ShowDialog(DelayMode.DelayByFrameCount, fastReplay);

            var (toggle, percent, timeScale) = await FindFastReplayControls();

            AssertFastReplayControlsInteractable(toggle, percent, timeScale, false);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task FastReplayToggleOnAndTurnToggleOff_PercentAndSpeedAreNotInteractable(
            [Values(DelayMode.NoDelay, DelayMode.DelayByTimestamp)] DelayMode delayMode)
        {
            using var sut = await ShowDialog(delayMode, fastReplay: true);

            await Toggle("FastReplayEnabled", false);
            var (_, percent, timeScale) = await FindFastReplayControls();

            AssertPercentAndSpeedInteractable(percent, timeScale, false);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task FastReplayToggleOffAndTurnToggleOn_PercentAndSpeedAreInteractable(
            [Values(DelayMode.NoDelay, DelayMode.DelayByTimestamp)] DelayMode delayMode)
        {
            using var sut = await ShowDialog(delayMode, fastReplay: false);

            await Toggle("FastReplayEnabled", true);
            var (_, percent, timeScale) = await FindFastReplayControls();

            AssertPercentAndSpeedInteractable(percent, timeScale, true);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SelectDelayByFrameCountFromNoDelayOrDelayByTimestamp_FastReplayControlsAreNotInteractable(
            [Values(DelayMode.NoDelay, DelayMode.DelayByTimestamp)] DelayMode from,
            [Values] bool fastReplay)
        {
            using var sut = await ShowDialog(from, fastReplay);

            await SelectDelayMode(DelayMode.DelayByFrameCount);
            var (toggle, percent, timeScale) = await FindFastReplayControls();

            AssertFastReplayControlsInteractable(toggle, percent, timeScale, false);
        }

        [TestCase(DelayMode.NoDelay)]
        [TestCase(DelayMode.DelayByTimestamp)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            FastReplayToggleOnAndSelectNoDelayOrDelayByTimestampFromDelayByFrameCount_FastReplayControlsAreInteractable(
                DelayMode to)
        {
            using var sut = await ShowDialog(DelayMode.DelayByFrameCount, fastReplay: true);

            await SelectDelayMode(to);
            var (toggle, percent, timeScale) = await FindFastReplayControls();

            AssertFastReplayControlsInteractable(toggle, percent, timeScale, true);
        }

        [TestCase(DelayMode.NoDelay)]
        [TestCase(DelayMode.DelayByTimestamp)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            FastReplayToggleOffAndSelectNoDelayOrDelayByTimestampFromDelayByFrameCount_PercentAndSpeedAreNotInteractable(
                DelayMode to)
        {
            using var sut = await ShowDialog(DelayMode.DelayByFrameCount, fastReplay: false);

            await SelectDelayMode(to);
            var (_, percent, timeScale) = await FindFastReplayControls();

            AssertPercentAndSpeedInteractable(percent, timeScale, false);
        }

        [TestCase(DelayMode.NoDelay, DelayMode.DelayByTimestamp)]
        [TestCase(DelayMode.DelayByTimestamp, DelayMode.NoDelay)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task FastReplayToggleOnAndSelectBetweenNoDelayAndDelayByTimestamp_FastReplayControlsAreInteractable(
            DelayMode from, DelayMode to)
        {
            using var sut = await ShowDialog(from, fastReplay: true);

            await SelectDelayMode(to);
            var (toggle, percent, timeScale) = await FindFastReplayControls();

            AssertFastReplayControlsInteractable(toggle, percent, timeScale, true);
        }

        [TestCase(DelayMode.NoDelay, DelayMode.DelayByTimestamp)]
        [TestCase(DelayMode.DelayByTimestamp, DelayMode.NoDelay)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task FastReplayToggleOffAndSelectBetweenNoDelayAndDelayByTimestamp_PercentAndSpeedAreNotInteractable(
            DelayMode from, DelayMode to)
        {
            using var sut = await ShowDialog(from, fastReplay: false);

            await SelectDelayMode(to);
            var (_, percent, timeScale) = await FindFastReplayControls();

            AssertPercentAndSpeedInteractable(percent, timeScale, false);
        }

        [TestCase(DelayMode.NoDelay)]
        [TestCase(DelayMode.DelayByTimestamp)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DelayModeNoDelayOrDelayByTimestampAndFastReplayOnAndClickStart_ConfigFastReplayIsTrue(
            DelayMode delayMode)
        {
            _config.DelayMode = delayMode;
            _config.FastReplay = true;
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("StartButton");

            Assert.That(_config.FastReplay, Is.True);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DelayModeDelayByFrameCountAndClickStart_ConfigFastReplayIsFalse()
        {
            _config.DelayMode = DelayMode.DelayByFrameCount;
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("StartButton");

            Assert.That(_config.FastReplay, Is.False);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DelayModeDelayByFrameCountAndClickStart_InputsOtherThanDelayModeDoNotAffectConfigFastReplay(
            [Values] bool fastReplayToggle)
        {
            _config.DelayMode = DelayMode.DelayByFrameCount;
            _config.FastReplay = fastReplayToggle;
            using var sut = new ReplayDialog(_config, TestYamlEntities().ToList());
            sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("StartButton");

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
    }
}
