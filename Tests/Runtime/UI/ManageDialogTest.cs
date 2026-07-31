// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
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
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    [FocusGameView]
    public sealed class ManageDialogTest : IDisposable
    {
        private static readonly GameObjectFinder s_finder = new(0.5D);
        private Config _config;
        private ManageDialog? _sut;

        public void Dispose()
        {
            _sut?.Dispose();
            _sut = null;
        }

        private const string TestDirectoryPath = "/Path/To/YAML/";

        private static List<YamlEntity> TestYamlEntities()
        {
            return new List<YamlEntity>
            {
                new YamlEntity(TestDirectoryPath + "123.yaml", null!, null!),
                new YamlEntity(TestDirectoryPath + "456.yaml", null!, null!),
                new YamlEntity(TestDirectoryPath + "789.yaml", null!, null!),
            };
        }

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            _config = new Config { DirectoryPath = TestDirectoryPath };
            _sut?.Dispose();
            _sut = null;
        }

        [TearDown]
        public void TearDown()
        {
            _sut?.Dispose();
            _sut = null;
            UkaiCanvas.DisposeInstance();
        }

        private static async UniTask Click(string name)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null, $"Button '{name}' not found");

            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCloseButton_ReturnsClose()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("CloseButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ManageDialogResult.Close));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickEditButton_ReturnsEditAndSetsFilePath()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("EditButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ManageDialogResult.Edit));
            Assert.That(_config.FilePath, Is.EqualTo(TestDirectoryPath + "123.yaml"));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_SelectYamlFile_DrawsMetadataAndScreenshot()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            // YamlFile dropdown → select second entry
            var dropdownMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "YamlFile");
            var dropdownResult = await s_finder.FindByMatcherAsync(dropdownMatcher);
            var dropdown = dropdownResult.GameObject.GetComponent<Dropdown>();
            dropdown.value = 1;

            await Awaitable.NextFrameAsync();

            // Metadata text area should be populated
            var textMatcher = new ComponentMatcher(componentType: typeof(Text), name: "Metadata");
            var textResult = await s_finder.FindByMatcherAsync(textMatcher, reachable: false);
            Assert.That(textResult.GameObject, Is.Not.Null, "Metadata text should be visible");
            Assert.That(textResult.GameObject.GetComponent<Text>().text, Is.Not.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_ConfigFilePathMatchesEntry_Preselected()
        {
            _config.FilePath = TestDirectoryPath + "456.yaml";
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("EditButton");
            await resultTask;

            // Edit sets config.FilePath to the currently selected entry; it should be 456.yaml (index 1)
            Assert.That(_config.FilePath, Is.EqualTo(TestDirectoryPath + "456.yaml"));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickDelete_ShowsConfirmDialog()
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");
            _config = new Config
                { DirectoryPath = Path.GetDirectoryName(yamlPath) ?? string.Empty, FilePath = yamlPath };
            _sut?.Dispose();
            _sut = new ManageDialog(_config);

            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();

            // ConfirmDialog should appear
            var confirmMatcher = new ComponentMatcher(componentType: typeof(Button), name: "ConfirmButton");
            var confirmResult = await s_finder.FindByMatcherAsync(confirmMatcher, interactable: true);
            Assert.That(confirmResult.GameObject, Is.Not.Null, "ConfirmButton should appear");

            // File should NOT be deleted yet
            Assert.That(File.Exists(yamlPath), Is.True, "YAML should not be deleted until confirmed");

            // Cleanup
            if (File.Exists(yamlPath)) File.Delete(yamlPath);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_DeleteConfirmed_DeletesFilesAndReloadsList()
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");
            _config = new Config
                { DirectoryPath = Path.GetDirectoryName(yamlPath) ?? string.Empty, FilePath = yamlPath };
            var metaPath = _config.MetadataPath;
            await File.WriteAllTextAsync(metaPath, "title: test\n");
            _sut?.Dispose();
            _sut = new ManageDialog(_config);

            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            // Files should be deleted
            Assert.That(File.Exists(yamlPath), Is.False, "YAML should be deleted after confirm");
            Assert.That(File.Exists(metaPath), Is.False, "metadata should be deleted after confirm");

            // ManageDialog should still be visible (CloseButton still reachable)
            var closeMatcher = new ComponentMatcher(componentType: typeof(Button), name: "CloseButton");
            var closeResult = await s_finder.FindByMatcherAsync(closeMatcher, interactable: true);
            Assert.That(closeResult.GameObject, Is.Not.Null, "ManageDialog should still be open after delete");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_DeleteDismissed_KeepsFiles()
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");
            _config = new Config
                { DirectoryPath = Path.GetDirectoryName(yamlPath) ?? string.Empty, FilePath = yamlPath };
            _sut?.Dispose();
            _sut = new ManageDialog(_config);

            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("DismissButton");
            await Awaitable.NextFrameAsync();

            // File should still exist
            Assert.That(File.Exists(yamlPath), Is.True, "YAML should be kept when delete is dismissed");

            // Cleanup
            if (File.Exists(yamlPath)) File.Delete(yamlPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_DialogFitsWithinCanvasHeight()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var canvasResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Canvas), "UkaiCanvas"), reachable: false);
            var canvasRt = canvasResult.GameObject.GetComponent<RectTransform>();

            var bodyResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBody"), reachable: false);
            var bodyRt = bodyResult.GameObject.GetComponent<RectTransform>();

            var canvasRect = canvasRt.rect;
            var bodyRect = UiLayoutUtils.GetLocalRect(bodyRt, canvasRt);

            Assert.That(UiLayoutUtils.IsWithin(bodyRect, canvasRect), Is.True);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_BottomButtonRowFitsWithinDialogWidth()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bodyResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBody"), reachable: false);
            var bodyRt = bodyResult.GameObject.GetComponent<RectTransform>();

            var closeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CloseButton"), interactable: true);
            var closeRt = closeResult.GameObject.GetComponent<RectTransform>();

            var deleteResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "DeleteButton"), interactable: true);
            var deleteRt = deleteResult.GameObject.GetComponent<RectTransform>();

            var editResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "EditButton"), interactable: true);
            var editRt = editResult.GameObject.GetComponent<RectTransform>();

            var bodyRect = UiLayoutUtils.GetLocalRect(bodyRt, bodyRt);

            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(closeRt, bodyRt), bodyRect), Is.True,
                "CloseButton must fit within dialog width");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(deleteRt, bodyRt), bodyRect), Is.True,
                "DeleteButton must fit within dialog width");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(editRt, bodyRt), bodyRect), Is.True,
                "EditButton must fit within dialog width");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_ButtonLabelTextHasSufficientContrastAgainstButtonBackground()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var buttonNames = new[] { "CloseButton", "DeleteButton", "EditButton" };
            var labelColors = new Color[buttonNames.Length];
            for (var i = 0; i < buttonNames.Length; i++)
            {
                var buttonResult = await s_finder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), buttonNames[i]), interactable: true);
                var labelText = buttonResult.GameObject.GetComponentInChildren<Text>();
                labelColors[i] = labelText.color;
            }

            // White-on-white fails contrast: label R > 0.9 is considered white-on-white (insufficient)
            // Sufficient contrast means the label is dark (luminance < 0.3)
            Assert.That(labelColors, Has.All.Matches<Color>(c => c.r < 0.3f && c.g < 0.3f && c.b < 0.3f));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_EditButtonLabelReadsEditMetadata()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var editResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "EditButton"), interactable: true);
            var labelText = editResult.GameObject.GetComponentInChildren<Text>();

            Assert.That(labelText.text, Is.EqualTo("Edit Metadata"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [Timeout(10000)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ElementBehindDialog_CannotBeClickedThrough()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            // Place an interactable button at the bottom-left corner of the screen,
            // outside the centered dialog body, inside UkaiCanvas so it shares the same render space.
            // Before the scrim is added the corner is uncovered and the button is reachable;
            // after the full-screen scrim Image is added the button becomes blocked.
            var ukaiCanvasResult = await s_finder.FindByNameAsync("UkaiCanvas", reachable: false);
            var canvas = ukaiCanvasResult.GameObject.GetComponent<Canvas>();
            var go = new GameObject("BackgroundButton");
            var rt = go.AddComponent<RectTransform>();
            go.transform.SetParent(canvas.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(80, 30);
            rt.anchoredPosition = new Vector2(50, 30);
            go.AddComponent<Image>();
            go.AddComponent<Button>();
            go.transform.SetAsFirstSibling();

            await Awaitable.NextFrameAsync();

            // The background button should NOT be reachable while ManageDialog is shown (scrim blocks it)
            var shortFinder = new GameObjectFinder();
            TimeoutException? caughtEx = null;
            try
            {
                await shortFinder.FindByNameAsync("BackgroundButton", reachable: true);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "BackgroundButton behind ManageDialog should be unreachable");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "Verify the screenshots from the following perspectives: dialog within screen bounds, no vertical overflow; bottom buttons ordered left→right Close, Delete, Edit Metadata; no overlap; text/background contrast")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersDialogWithinScreenAndBottomButtonRow()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();
        }

        // --- Backend integration: Download button ---

        private static string BuildMetaYaml(string deviceUniqueIdentifier, bool uploaded, string title = "Test Capture")
        {
            return $@"!Metadata
captureConditions: !InitializeAction
  schemaVersion: 6
  captureDateTime: 2026-01-01T00:00:00.0000000+00:00
  deviceUniqueIdentifier: {deviceUniqueIdentifier}
  deviceName: TestDevice
  deviceModel: TestModel
  operatingSystem: TestOS
  screenWidth: 800
  screenHeight: 480
  applicationVersion: 0.1.0
  unityVersion: 6000.0.35f1
  activeSceneName: Playground
  timeoutSeconds: 1
  frameCount: 1
  unscaledTime: 1
  screenshot:
actionCount: 0
title: '{title}'
uploaded: {(uploaded ? "true" : "false")}
";
        }

        private async Task<(string YamlPath, string MetaPath)> CreateCaptureFile(string deviceUniqueIdentifier,
            bool uploaded)
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");
            _config = new Config
                { DirectoryPath = Path.GetDirectoryName(yamlPath) ?? string.Empty, FilePath = yamlPath };
            var metaPath = _config.MetadataPath;
            await File.WriteAllTextAsync(metaPath, BuildMetaYaml(deviceUniqueIdentifier, uploaded));
            return (yamlPath, metaPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendNotSet_DownloadButtonIsHidden()
        {
            _config.Backend = null;
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var shortFinder = new GameObjectFinder(0.5D);
            Exception? downloadCaughtEx = null;
            try
            {
                await shortFinder.FindByMatcherAsync(new ComponentMatcher(typeof(Button), "DownloadButton"));
            }
            catch (TimeoutException ex)
            {
                downloadCaughtEx = ex;
            }

            Assert.That(downloadCaughtEx, Is.Not.Null, "DownloadButton should not be active when Backend is not set");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSet_DownloadButtonIsVisible()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var downloadResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "DownloadButton"), interactable: true);
            Assert.That(downloadResult.GameObject, Is.Not.Null);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSet_DeviceNameButtonIsNotShown()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var shortFinder = new GameObjectFinder(0.5D);
            Exception? deviceNameCaughtEx = null;
            try
            {
                await shortFinder.FindByMatcherAsync(new ComponentMatcher(typeof(Button), "DeviceNameButton"));
            }
            catch (TimeoutException ex)
            {
                deviceNameCaughtEx = ex;
            }

            Assert.That(deviceNameCaughtEx, Is.Not.Null, "DeviceNameButton should not exist in ManageDialog");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickDownloadButton_ReturnsDownload()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("DownloadButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ManageDialogResult.Download));
        }

        // --- Source dropdown ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SourceDropdownMyDevice_ListsMyDeviceEntries()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var sourceMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "Source");
            var sourceResult = await s_finder.FindByMatcherAsync(sourceMatcher);
            var sourceDropdown = sourceResult.GameObject.GetComponent<Dropdown>();
            sourceDropdown.value = 0; // MyDevice
            await Awaitable.NextFrameAsync();

            var yamlFileMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "YamlFile");
            var yamlFileResult = await s_finder.FindByMatcherAsync(yamlFileMatcher);
            var yamlFileDropdown = yamlFileResult.GameObject.GetComponent<Dropdown>();

            Assert.That(yamlFileDropdown.options.Count, Is.EqualTo(3),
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

                _sut?.Dispose();
                _sut = new ManageDialog(_config, TestYamlEntities());
                _sut.ShowDialogAsync().Forget();
                await Awaitable.NextFrameAsync();

                var sourceMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "Source");
                var sourceResult = await s_finder.FindByMatcherAsync(sourceMatcher);
                var sourceDropdown = sourceResult.GameObject.GetComponent<Dropdown>();
                sourceDropdown.value = 1; // Download
                await Awaitable.NextFrameAsync();

                var yamlFileMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "YamlFile");
                var yamlFileResult = await s_finder.FindByMatcherAsync(yamlFileMatcher);
                var yamlFileDropdown = yamlFileResult.GameObject.GetComponent<Dropdown>();

                Assert.That(yamlFileDropdown.options.Count, Is.EqualTo(1),
                    "Download source should list the downloaded entry");

                // teardown
                await Click("CloseButton");
            }
            finally
            {
                Config.BaseDirectory = originalBaseDirectory;
            }
        }

        // --- Delete: backend integration ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeleteUploadedOwnDeviceDataWithBackend_ConfirmMessageMentionsBackendDeletion()
        {
            var (yamlPath, metaPath) = await CreateCaptureFile(SystemInfo.deviceUniqueIdentifier, uploaded: true);
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new ManageDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();

            var messageResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Message"), reachable: false);
            var message = messageResult.GameObject.GetComponent<Text>().text;
            Assert.That(message,
                Does.Contain("backend").IgnoreCase.Or.Contain("cloud").IgnoreCase.Or.Contain("upload").IgnoreCase,
                "Confirm message should mention backend deletion");

            // teardown
            await Click("DismissButton");
            if (File.Exists(yamlPath)) File.Delete(yamlPath);
            if (File.Exists(metaPath)) File.Delete(metaPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeleteUploadedOwnDeviceDataConfirmed_CallsDeleteAsyncThenDeletesLocalFiles()
        {
            var (yamlPath, metaPath) = await CreateCaptureFile(SystemInfo.deviceUniqueIdentifier, uploaded: true);
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new ManageDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.WasDeleteAsyncCalled, Is.True,
                "DeleteAsync should be called for own-device uploaded data");
            Assert.That(File.Exists(yamlPath), Is.False, "YAML should be deleted after backend deletion succeeds");
            Assert.That(File.Exists(metaPath), Is.False, "metadata should be deleted after backend deletion succeeds");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeleteBackendFails_KeepsLocalFilesAndLogsError()
        {
            var (yamlPath, metaPath) = await CreateCaptureFile(SystemInfo.deviceUniqueIdentifier, uploaded: true);
            var spyBackend = new SpyBackend { DeleteAsyncException = new BackendException("delete failed") };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new ManageDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            LogAssert.Expect(LogType.Exception,
                new System.Text.RegularExpressions.Regex("BackendException: delete failed"));

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            var errorResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            Assert.That(errorResult.GameObject, Is.Not.Null, "ErrorDialog should appear when backend deletion fails");

            await Click("OkButton");
            await Awaitable.NextFrameAsync();

            Assert.That(File.Exists(yamlPath), Is.True, "YAML should be kept when backend deletion fails");
            Assert.That(File.Exists(metaPath), Is.True, "metadata should be kept when backend deletion fails");

            // teardown
            await Click("CloseButton");
            if (File.Exists(yamlPath)) File.Delete(yamlPath);
            if (File.Exists(metaPath)) File.Delete(metaPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeleteOtherDeviceData_DeletesLocalOnly()
        {
            var (yamlPath, metaPath) = await CreateCaptureFile("other-device-id", uploaded: true);
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new ManageDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.WasDeleteAsyncCalled, Is.False,
                "DeleteAsync should not be called for other-device data");
            Assert.That(File.Exists(yamlPath), Is.False, "YAML should still be deleted locally");
            Assert.That(File.Exists(metaPath), Is.False, "metadata should still be deleted locally");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeleteNotUploadedData_DeletesLocalOnly()
        {
            var (yamlPath, metaPath) = await CreateCaptureFile(SystemInfo.deviceUniqueIdentifier, uploaded: false);
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new ManageDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.WasDeleteAsyncCalled, Is.False,
                "DeleteAsync should not be called for not-yet-uploaded data");
            Assert.That(File.Exists(yamlPath), Is.False, "YAML should still be deleted locally");
            Assert.That(File.Exists(metaPath), Is.False, "metadata should still be deleted locally");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSet_AllBottomButtonsFitWithinDialogWidth()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bodyResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBody"), reachable: false);
            var bodyRt = bodyResult.GameObject.GetComponent<RectTransform>();
            var bodyRect = UiLayoutUtils.GetLocalRect(bodyRt, bodyRt);

            foreach (var buttonName in new[] { "CloseButton", "DeleteButton", "EditButton", "DownloadButton" })
            {
                var buttonResult = await s_finder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), buttonName), interactable: true);
                var buttonRt = buttonResult.GameObject.GetComponent<RectTransform>();
                Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(buttonRt, bodyRt), bodyRect), Is.True,
                    $"{buttonName} must fit within dialog width");
            }

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "Verify the screenshots from the following perspectives: no device-name button rendered in the bottom button row; remaining buttons rendered center-aligned and packed left→right in the order Close, Delete, Edit Metadata, Download; balanced spacing between buttons; label/background contrast; font size, style, and family consistent across buttons; no missing glyphs (tofu/blank); no sprite distortion, bleeding, or unintended clipping")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSet_RendersDownloadButton()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CloseButton");
        }
    }
}
