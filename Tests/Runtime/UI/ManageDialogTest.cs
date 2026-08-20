// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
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
using Ukai.Backends;
using Ukai.Internals;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using Ukai.UI.Common;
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
            _config = new Config
            {
                DirectoryPath = TestDirectoryPath,
                DeviceNames = new DeviceNameMapCache(), // isolate from the process-wide Shared instance
            };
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

        // --- YamlFile row helpers ---

        private static string RowNameOf(string yamlPath) =>
            $"YamlFile:{Path.GetFileNameWithoutExtension(yamlPath)}";

        private static string RowName(YamlEntity entity) => RowNameOf(entity.YamlFilePath);

        // Thin adapters over ListViewTestUtils: they bind this dialog's scroll/content names and the
        // YamlEntity-to-row-name mapping once, so test bodies keep the domain vocabulary.
        private static UniTask<GameObject> FindRowAsync(YamlEntity entity) =>
            ListViewTestUtils.FindRowAsync(RowName(entity));

        private static UniTask ToggleRowAsync(string rowName) =>
            ListViewTestUtils.ToggleRowAsync("YamlFileScroll", rowName);

        private static UniTask ToggleRowAsync(YamlEntity entity) => ToggleRowAsync(RowName(entity));

        private static (string Subject, string DeviceName) GetRowTexts(GameObject row) =>
            ListViewTestUtils.GetRowTexts(row);

        private static UniTask<List<GameObject>> GetYamlFileRowsAsync() =>
            ListViewTestUtils.GetRowsAsync("YamlFileContent");

        private static UniTask<List<Toggle>> GetRowTogglesAsync() =>
            ListViewTestUtils.GetRowTogglesAsync("YamlFileContent");

        private static UniTask<Button> FindButtonAsync(string name) => ListViewTestUtils.FindButtonAsync(name);

        // --- Metadata fixture helpers (real files on disk; YamlEntity.ReadMetadata always reads from disk) ---

        private static string BuildMetaYaml(string title = "Test Capture", string deviceName = "TestDevice",
            string deviceUniqueIdentifier = "test-device-id", bool uploaded = false, string? description = null,
            DateTime captureDateTime = default, int actionCount = 0)
        {
            // Offset-less captureDateTime (VYaml's DateTimeFormatter parses it with DateTimeStyles.RoundtripKind,
            // so no timezone conversion applies -- keeps the expected formatted string independent of the
            // test-runner's local timezone). Formatted with InvariantCulture so the fixture's own year digits
            // do not shift under a non-Gregorian CurrentCulture.
            var captureDateTimeText =
                captureDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture);
            var descriptionLine = description != null ? $"description: '{description}'\n" : "";
            return $@"!Metadata
captureConditions: !InitializeAction
  schemaVersion: 6
  captureDateTime: {captureDateTimeText}
  deviceUniqueIdentifier: {deviceUniqueIdentifier}
  deviceName: {deviceName}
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
actionCount: {actionCount}
title: '{title}'
{descriptionLine}uploaded: {(uploaded ? "true" : "false")}
";
        }

        private static async Task<YamlEntity> CreateEntryWithMetadataAsync(Config config, string title,
            string deviceName, string deviceUniqueIdentifier = "test-device-id", string? description = null,
            DateTime captureDateTime = default, int actionCount = 0)
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");
            var metaPath = Config.GetMetadataPath(yamlPath);
            await File.WriteAllTextAsync(metaPath,
                BuildMetaYaml(title: title, deviceName: deviceName, deviceUniqueIdentifier: deviceUniqueIdentifier,
                    description: description, captureDateTime: captureDateTime, actionCount: actionCount));
            return new YamlEntity(yamlPath, metaPath, config);
        }

        private static async Task<YamlEntity> CreateEntryWithoutMetadataAsync(Config config)
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");
            var metaPath = Config.GetMetadataPath(yamlPath); // deliberately never written
            return new YamlEntity(yamlPath, metaPath, config);
        }

        private static async Task<List<YamlEntity>> CreateEntriesWithMetadataAsync(Config config, int count)
        {
            var entries = new List<YamlEntity>();
            for (var i = 0; i < count; i++)
                entries.Add(await CreateEntryWithMetadataAsync(config, $"Capture {i:00}", $"Stale {i:00}",
                    deviceUniqueIdentifier: $"device-{i:00}"));
            return entries;
        }

        private static RectTransform GetLabelRect(GameObject row, string labelName) =>
            (RectTransform)row.GetComponentsInChildren<Text>(true).First(t => t.name == labelName).transform;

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

            await ToggleRowAsync(RowNameOf(yamlPath));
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

            await ToggleRowAsync(RowNameOf(yamlPath));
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

            await ToggleRowAsync(RowNameOf(yamlPath));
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

            var closeRt = (await FindButtonAsync("CloseButton")).GetComponent<RectTransform>();
            var deleteRt = (await FindButtonAsync("DeleteButton")).GetComponent<RectTransform>();
            var editRt = (await FindButtonAsync("EditButton")).GetComponent<RectTransform>();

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
                var button = await FindButtonAsync(buttonNames[i]);
                var labelText = button.GetComponentInChildren<Text>();
                labelColors[i] = labelText.color;
            }

            // White-on-white fails contrast: label R > 0.9 is considered white-on-white (insufficient)
            // Sufficient contrast means the label is dark (luminance < 0.3)
            Assert.That(labelColors, Has.All.Matches<Color>(c => c.r < 0.3f && c.g < 0.3f && c.b < 0.3f));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_EditButtonLabelReadsEdit()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var editButton = await FindButtonAsync("EditButton");
            var labelText = editButton.GetComponentInChildren<Text>();

            Assert.That(labelText.text, Is.EqualTo("Edit"));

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

        // --- Detail texts removed ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheDetailTextsAreNotInTheDialog()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var bodyResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBody"), reachable: false);
            var texts = bodyResult.GameObject.GetComponentsInChildren<Text>(true);

            Assert.That(texts, Has.None.Matches<Text>(t => t.name == "Description"),
                "the description Text should no longer exist in the dialog");
            Assert.That(texts, Has.None.Matches<Text>(t => t.name == "CaptureDateTime"),
                "the capture date-time Text should no longer exist in the dialog");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RawMetadataTextIsNotInTheDialog()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var bodyResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBody"), reachable: false);
            var texts = bodyResult.GameObject.GetComponentsInChildren<Text>(true);

            Assert.That(texts, Has.None.Matches<Text>(t => t.name == "Metadata"),
                "the raw metadata dump Text should no longer exist in the dialog");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_ScreenshotImageIsNotInTheDialog()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var bodyResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBody"), reachable: false);
            var rawImages = bodyResult.GameObject.GetComponentsInChildren<RawImage>(true);

            Assert.That(rawImages, Has.None.Matches<RawImage>(t => t.name == "Screenshot"),
                "the screenshot preview should no longer exist in the dialog");

            // teardown
            await Click("CloseButton");
        }

        // --- YamlFile row content: subject / device name ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_EachYamlFileRowShowsTheSubjectAndTheMappedDeviceName()
        {
            // The device name frozen into the capture's metadata ("Stale ...") must not be displayed;
            // the secondary label comes from the device-name map keyed by the device unique identifier.
            var entryA = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "Stale Alpha",
                deviceUniqueIdentifier: "device-a");
            var entryB = await CreateEntryWithMetadataAsync(_config, "Beta Capture", "Stale Beta",
                deviceUniqueIdentifier: "device-b");
            _config.Backend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-a", "Alice"), ("device-b", "Bob") },
            };
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entryA, entryB });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var rowA = await FindRowAsync(entryA);
            var rowB = await FindRowAsync(entryB);
            var (subjectA, deviceNameA) = GetRowTexts(rowA);
            var (subjectB, deviceNameB) = GetRowTexts(rowB);

            Assert.That(subjectA, Is.EqualTo("Alpha Capture"), "first row subject");
            Assert.That(deviceNameA, Is.EqualTo("Alice"), "first row device name");
            Assert.That(subjectB, Is.EqualTo("Beta Capture"), "second row subject");
            Assert.That(deviceNameB, Is.EqualTo("Bob"), "second row device name");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_AnEntrysDeviceIsNotInTheDeviceNameMap_ThatRowsSecondaryLabelIsEmpty()
        {
            var entry = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "Stale Alpha",
                deviceUniqueIdentifier: "unmapped-device");
            _config.Backend = new SpyBackend { DeviceNameMapResult = new[] { ("device-a", "Alice") } };
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entry });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var row = await FindRowAsync(entry);

            Assert.That(GetRowTexts(row).DeviceName, Is.Empty);

            // teardown
            await Click("CloseButton");
        }

        private static readonly TestCaseData[] s_deviceNameMapUnavailableCases =
        {
            new TestCaseData((IBackend?)null)
                .SetName("Shown_TheDeviceNameMapIsUnavailable_TheYamlFileRowsSecondaryLabelsAreEmpty(no backend)"),
            new TestCaseData(new SpyBackend
                    { FetchDeviceNameMapAsyncException = new BackendException("fetch failed") })
                .SetName("Shown_TheDeviceNameMapIsUnavailable_TheYamlFileRowsSecondaryLabelsAreEmpty(failing fetch)"),
        };

        [TestCaseSource(nameof(s_deviceNameMapUnavailableCases))]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheDeviceNameMapIsUnavailable_TheYamlFileRowsSecondaryLabelsAreEmpty(
            IBackend? backend)
        {
            var entryA = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "Stale Alpha",
                deviceUniqueIdentifier: "device-a");
            var entryB = await CreateEntryWithMetadataAsync(_config, "Beta Capture", "Stale Beta",
                deviceUniqueIdentifier: "device-b");
            _config.Backend = backend;

            // SpyLogger keeps the cache's fetch-failure log out of Unity's log handler, which would
            // otherwise fail the failing-fetch case as an unexpected exception log.
            _config.DeviceNames = new DeviceNameMapCache(new SpyLogger());
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entryA, entryB });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var rowA = await FindRowAsync(entryA);
            var rowB = await FindRowAsync(entryB);

            Assert.That(GetRowTexts(rowA).DeviceName, Is.Empty, "first row device name");
            Assert.That(GetRowTexts(rowB).DeviceName, Is.Empty, "second row device name");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheYamlFileRowsDoNotShowTheActionCount()
        {
            var entry = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "Stale Alpha",
                deviceUniqueIdentifier: "device-a", actionCount: 4126);
            _config.Backend = new SpyBackend { DeviceNameMapResult = new[] { ("device-a", "DeviceAlpha") } };
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entry });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var row = await FindRowAsync(entry);
            var (subject, deviceName) = GetRowTexts(row);

            Assert.That(subject, Does.Not.Contain("4126").And.Not.Contain("4,126"), "subject");
            Assert.That(deviceName, Does.Not.Contain("4126").And.Not.Contain("4,126"), "device name");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EntryWithoutAMetadataFile_ThatEntrysRowShowsTheYamlFileNameAsSubject()
        {
            var entry = await CreateEntryWithoutMetadataAsync(_config);
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entry });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var row = await FindRowAsync(entry);
            var (subject, deviceName) = GetRowTexts(row);

            Assert.That(subject, Is.EqualTo(Path.GetFileNameWithoutExtension(entry.YamlFilePath)), "subject");
            Assert.That(deviceName, Is.Empty, "device name");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ManyYamlEntries_OnlyTheRowsAroundTheScrollPositionExistInTheList()
        {
            var manyEntries = Enumerable.Range(0, 30)
                .Select(i => new YamlEntity($"{TestDirectoryPath}{i:00}.yaml", null!, null!))
                .ToList();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, manyEntries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), "YamlFileScroll"), reachable: false);
            var scrollRt = scrollResult.GameObject.GetComponent<RectTransform>();
            var contentResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(RectTransform), "YamlFileContent"), reachable: false);
            var contentRt = contentResult.GameObject.GetComponent<RectTransform>();
            var rows = await GetYamlFileRowsAsync();

            Assert.That(rows, Has.Count.LessThan(manyEntries.Count), "bound row count");
            Assert.That(contentRt.rect.height, Is.GreaterThan(scrollRt.rect.height),
                "the content height still exceeds the viewport height");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ManyYamlEntries_TheVerticalScrollbarIsShown()
        {
            var manyEntries = Enumerable.Range(0, 30)
                .Select(i => new YamlEntity($"{TestDirectoryPath}{i:00}.yaml", null!, null!))
                .ToList();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, manyEntries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync(); // the ScrollRect settles the scrollbar visibility in its LateUpdate

            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), "YamlFileScroll"), reachable: false);
            var scrollbar = scrollResult.GameObject.GetComponent<ScrollRect>().verticalScrollbar;

            Assert.That(scrollbar, Is.Not.Null, "vertical scrollbar wired to the ScrollRect");
            Assert.That(scrollbar.gameObject.activeInHierarchy, Is.True, "vertical scrollbar shown");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task FewYamlEntries_TheVerticalScrollbarIsHidden()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities()); // three entries fit the viewport
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync(); // the ScrollRect settles the scrollbar visibility in its LateUpdate

            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), "YamlFileScroll"), reachable: false);
            var scrollbar = scrollResult.GameObject.GetComponent<ScrollRect>().verticalScrollbar;

            Assert.That(scrollbar, Is.Not.Null, "vertical scrollbar wired to the ScrollRect");
            Assert.That(scrollbar.gameObject.activeInHierarchy, Is.False, "vertical scrollbar hidden");

            // teardown
            await Click("CloseButton");
        }

        // --- Row toggles ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_AllRowTogglesAreOff()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var toggles = await GetRowTogglesAsync();

            Assert.That(toggles, Has.All.Matches<Toggle>(t => !t.isOn));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SingleClickTheBodyOfAYamlFileRow_NoRowIsChecked()
        {
            var entries = TestYamlEntities();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var rowBody = (await FindRowAsync(entries[1])).transform.Find("ClickArea").gameObject;
            PointerUtils.ClickThroughHierarchy(rowBody, clickCount: 1);
            await Awaitable.NextFrameAsync();

            var toggles = await GetRowTogglesAsync();
            var editButton = await FindButtonAsync("EditButton");
            var deleteButton = await FindButtonAsync("DeleteButton");

            Assert.That(toggles, Has.All.Matches<Toggle>(t => !t.isOn), "row toggles");
            Assert.That(editButton.interactable, Is.False, "EditButton");
            Assert.That(deleteButton.interactable, Is.False, "DeleteButton");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheEditAndDeleteButtonsAreNotInteractable()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var editButton = await FindButtonAsync("EditButton");
            var deleteButton = await FindButtonAsync("DeleteButton");

            Assert.That(editButton.interactable, Is.False, "EditButton");
            Assert.That(deleteButton.interactable, Is.False, "DeleteButton");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleOneRowOn_TheEditAndDeleteButtonsAreInteractable()
        {
            var entries = TestYamlEntities();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(entries[1]);
            await Awaitable.NextFrameAsync();

            var editButton = await FindButtonAsync("EditButton");
            var deleteButton = await FindButtonAsync("DeleteButton");

            Assert.That(editButton.interactable, Is.True, "EditButton");
            Assert.That(deleteButton.interactable, Is.True, "DeleteButton");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleTwoRowsOn_OnlyTheDeleteButtonIsInteractable()
        {
            var entries = TestYamlEntities();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(entries[0]);
            await ToggleRowAsync(entries[1]);
            await Awaitable.NextFrameAsync();

            var editButton = await FindButtonAsync("EditButton");
            var deleteButton = await FindButtonAsync("DeleteButton");

            Assert.That(editButton.interactable, Is.False, "EditButton must be disabled with two toggles on");
            Assert.That(deleteButton.interactable, Is.True, "DeleteButton must be enabled with two toggles on");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleARowOnThenOff_TheEditAndDeleteButtonsAreNotInteractable()
        {
            var entries = TestYamlEntities();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(entries[0]);
            await ToggleRowAsync(entries[0]);
            await Awaitable.NextFrameAsync();

            var editButton = await FindButtonAsync("EditButton");
            var deleteButton = await FindButtonAsync("DeleteButton");

            Assert.That(editButton.interactable, Is.False, "EditButton");
            Assert.That(deleteButton.interactable, Is.False, "DeleteButton");

            // teardown
            await Click("CloseButton");
        }

        // --- Select all / Deselect all ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSelectAllButton_AllRowTogglesAreOn()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SelectAllButton");
            await Awaitable.NextFrameAsync();

            var toggles = await GetRowTogglesAsync();

            Assert.That(toggles, Has.All.Matches<Toggle>(t => t.isOn));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSelectAllButtonThenDeselectAllButton_AllRowTogglesAreOff()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SelectAllButton");
            await Awaitable.NextFrameAsync();
            await Click("DeselectAllButton");
            await Awaitable.NextFrameAsync();

            var toggles = await GetRowTogglesAsync();

            Assert.That(toggles, Has.All.Matches<Toggle>(t => !t.isOn));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSelectAllButtonThenDeselectAllButton_TheEditAndDeleteButtonsAreNotInteractable()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SelectAllButton");
            await Awaitable.NextFrameAsync();
            await Click("DeselectAllButton");
            await Awaitable.NextFrameAsync();

            var editButton = await FindButtonAsync("EditButton");
            var deleteButton = await FindButtonAsync("DeleteButton");

            Assert.That(editButton.interactable, Is.False, "EditButton");
            Assert.That(deleteButton.interactable, Is.False, "DeleteButton");

            // teardown
            await Click("CloseButton");
        }

        // --- Edit ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleTheSecondYamlFileRowThenClickEditButton_TheToggledEntryIsEdited()
        {
            var entries = TestYamlEntities();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(entries[1]);
            await Awaitable.NextFrameAsync();
            await Click("EditButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ManageDialogResult.Edit), "dialog result");
            Assert.That(_config.FilePath, Is.EqualTo(entries[1].YamlFilePath), "configured file path");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleARowBelowTheScrollFoldThenClickEditButton_TheToggledEntryIsEdited()
        {
            var manyEntries = Enumerable.Range(0, 30)
                .Select(i => new YamlEntity($"{TestDirectoryPath}{i:00}.yaml", null!, null!))
                .ToList();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, manyEntries);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(manyEntries[25]); // ToggleRowAsync scrolls the row into view first
            await Awaitable.NextFrameAsync();
            await Click("EditButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ManageDialogResult.Edit), "dialog result");
            Assert.That(_config.FilePath, Is.EqualTo(manyEntries[25].YamlFilePath), "configured file path");
        }

        [Test]
        [Category("Acceptance")]
        [Timeout(5000)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DoubleClickTheBodyOfTheSecondYamlFileRow_TheDoubleClickedEntryIsEdited()
        {
            var entries = TestYamlEntities();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            var rowBody = (await FindRowAsync(entries[1])).transform.Find("ClickArea").gameObject;
            PointerUtils.ClickThroughHierarchy(rowBody, clickCount: 1);
            PointerUtils.ClickThroughHierarchy(rowBody, clickCount: 2);
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ManageDialogResult.Edit), "dialog result");
            Assert.That(_config.FilePath, Is.EqualTo(entries[1].YamlFilePath), "configured file path");
        }

        [Test]
        [Category("Acceptance")]
        [Timeout(5000)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DoubleClickAYamlFileRowWhileADifferentRowIsChecked_TheDoubleClickedEntryIsEdited()
        {
            var entries = TestYamlEntities();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(entries[0]);
            await Awaitable.NextFrameAsync();
            PointerUtils.Click(await FindRowAsync(entries[2]), clickCount: 2);
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ManageDialogResult.Edit), "dialog result");
            Assert.That(_config.FilePath, Is.EqualTo(entries[2].YamlFilePath), "configured file path");
        }

        // --- Delete via row toggles ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleTheSecondYamlFileRowThenDeleteConfirmed_TheToggledEntrysFilesAreDeleted()
        {
            var entryA = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "DeviceAlpha");
            var entryB = await CreateEntryWithMetadataAsync(_config, "Beta Capture", "DeviceBeta");
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entryA, entryB });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(entryB);
            await Awaitable.NextFrameAsync();
            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            var entryBMetaPath = Config.GetMetadataPath(entryB.YamlFilePath);
            var entryAMetaPath = Config.GetMetadataPath(entryA.YamlFilePath);
            Assert.That(File.Exists(entryB.YamlFilePath), Is.False, "the toggled entry's YAML should be deleted");
            Assert.That(File.Exists(entryBMetaPath), Is.False, "the toggled entry's metadata should be deleted");
            Assert.That(File.Exists(entryA.YamlFilePath), Is.True, "the other entry's YAML should be kept");
            Assert.That(File.Exists(entryAMetaPath), Is.True, "the other entry's metadata should be kept");

            // teardown
            await Click("CloseButton");
            if (File.Exists(entryA.YamlFilePath)) File.Delete(entryA.YamlFilePath);
            if (File.Exists(entryAMetaPath)) File.Delete(entryAMetaPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleTwoRowsOnThenDeleteConfirmed_BothEntriesFilesAreDeleted()
        {
            var entryA = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "DeviceAlpha");
            var entryB = await CreateEntryWithMetadataAsync(_config, "Beta Capture", "DeviceBeta");
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entryA, entryB });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(entryA);
            await ToggleRowAsync(entryB);
            await Awaitable.NextFrameAsync();
            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            Assert.That(File.Exists(entryA.YamlFilePath), Is.False, "the first toggled entry's YAML");
            Assert.That(File.Exists(Config.GetMetadataPath(entryA.YamlFilePath)), Is.False,
                "the first toggled entry's metadata");
            Assert.That(File.Exists(entryB.YamlFilePath), Is.False, "the second toggled entry's YAML");
            Assert.That(File.Exists(Config.GetMetadataPath(entryB.YamlFilePath)), Is.False,
                "the second toggled entry's metadata");

            // teardown
            await Click("CloseButton");
        }

        // --- Source dropdown ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SourceDropdownMyDevice_TheYamlFileListShowsMyDeviceEntries()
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

            var rows = await GetYamlFileRowsAsync();

            Assert.That(rows.Count, Is.EqualTo(3), "MyDevice source should list the 3 test entries");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SourceDropdownDownload_TheYamlFileListShowsDownloadedEntries()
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

                var rows = await GetYamlFileRowsAsync();

                Assert.That(rows.Count, Is.EqualTo(1), "Download source should list the downloaded entry");

                // teardown
                await Click("CloseButton");
            }
            finally
            {
                Config.BaseDirectory = originalBaseDirectory;
            }
        }

        // --- Delete: list refresh ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeleteConfirmed_TheDeletedEntryIsNotInTheYamlFileList()
        {
            var baseDirectory = Path.Combine(Path.GetDirectoryName(PathHelper.CreateTemporaryFilePath("yaml"))!,
                "dir-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(baseDirectory);
            var keptYamlPath = Path.Combine(baseDirectory, "a-kept.yaml");
            var deletedYamlPath = Path.Combine(baseDirectory, "b-deleted.yaml");
            await File.WriteAllTextAsync(keptYamlPath, "---\n!NoteAction\n");
            await File.WriteAllTextAsync(deletedYamlPath, "---\n!NoteAction\n");
            _config = new Config { DirectoryPath = baseDirectory, FilePath = deletedYamlPath };
            _sut?.Dispose();
            _sut = new ManageDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(RowNameOf(deletedYamlPath));
            await Awaitable.NextFrameAsync();
            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            var rows = await GetYamlFileRowsAsync();

            Assert.That(rows.Select(r => r.name), Does.Not.Contain(RowNameOf(deletedYamlPath)),
                "the deleted entry's row");
            Assert.That(rows, Has.Count.EqualTo(1), "remaining row count");

            // teardown
            await Click("CloseButton");
            if (File.Exists(keptYamlPath)) File.Delete(keptYamlPath);
        }

        // --- Empty list ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NoYamlEntries_TheYamlFileListHasNoRows()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity>());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var rows = await GetYamlFileRowsAsync();

            Assert.That(rows, Is.Empty);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NoYamlEntries_TheEditAndDeleteButtonsAreNotInteractable()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity>());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var editButton = await FindButtonAsync("EditButton");
            var deleteButton = await FindButtonAsync("DeleteButton");

            Assert.That(editButton.interactable, Is.False, "EditButton");
            Assert.That(deleteButton.interactable, Is.False, "DeleteButton");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeleteTheOnlyEntryConfirmed_TheEditAndDeleteButtonsAreNotInteractable()
        {
            var baseDirectory = Path.Combine(Path.GetDirectoryName(PathHelper.CreateTemporaryFilePath("yaml"))!,
                "dir-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(baseDirectory);
            var yamlPath = Path.Combine(baseDirectory, "only.yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");
            _config = new Config { DirectoryPath = baseDirectory, FilePath = yamlPath };
            _sut?.Dispose();
            _sut = new ManageDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(RowNameOf(yamlPath));
            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            var editButton = await FindButtonAsync("EditButton");
            var deleteButton = await FindButtonAsync("DeleteButton");

            Assert.That(editButton.interactable, Is.False, "EditButton");
            Assert.That(deleteButton.interactable, Is.False, "DeleteButton");

            // teardown
            await Click("CloseButton");
        }

        // --- Layout: yaml file list ---

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheYamlFileListAndSelectButtonsFitWithinTheDialogBody()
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
            var bodyRect = UiLayoutUtils.GetLocalRect(bodyRt, bodyRt);

            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), "YamlFileScroll"), reachable: false);
            var scrollRt = scrollResult.GameObject.GetComponent<RectTransform>();

            var selectAllRt = (await FindButtonAsync("SelectAllButton")).GetComponent<RectTransform>();
            var deselectAllRt = (await FindButtonAsync("DeselectAllButton")).GetComponent<RectTransform>();

            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(scrollRt, bodyRt), bodyRect), Is.True,
                "the yaml file list must fit within the dialog body");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(selectAllRt, bodyRt), bodyRect), Is.True,
                "the Select all button must fit within the dialog body");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(deselectAllRt, bodyRt), bodyRect),
                Is.True, "the Deselect all button must fit within the dialog body");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheYamlFileListDoesNotOverlapTheSelectButtonsOrTheBottomButtons()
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

            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), "YamlFileScroll"), reachable: false);
            var scrollRect = UiLayoutUtils.GetLocalRect(scrollResult.GameObject.GetComponent<RectTransform>(),
                bodyRt);

            var selectAllRect = UiLayoutUtils.GetLocalRect(
                (await FindButtonAsync("SelectAllButton")).GetComponent<RectTransform>(), bodyRt);
            var deselectAllRect = UiLayoutUtils.GetLocalRect(
                (await FindButtonAsync("DeselectAllButton")).GetComponent<RectTransform>(), bodyRt);

            var buttonsResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(RectTransform), "Buttons"), reachable: false);
            var buttonsRect = UiLayoutUtils.GetLocalRect(buttonsResult.GameObject.GetComponent<RectTransform>(),
                bodyRt);

            Assert.That(scrollRect.Overlaps(selectAllRect), Is.False,
                "the list must not overlap the Select all button");
            Assert.That(scrollRect.Overlaps(deselectAllRect), Is.False,
                "the list must not overlap the Deselect all button");
            Assert.That(scrollRect.Overlaps(buttonsRect), Is.False, "the list must not overlap the button row");
            Assert.That(selectAllRect.Overlaps(deselectAllRect), Is.False,
                "the Select all button must not overlap the Deselect all button");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EntryWithoutADeviceName_ThatRowsSubjectLabelExtendsToTheRowsRightMargin()
        {
            var entry = await CreateEntryWithoutMetadataAsync(_config);
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entry });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var row = (await FindRowAsync(entry)).GetComponent<RectTransform>();
            var subject = GetLabelRect(row.gameObject, "PrimaryLabel");

            var actualRightInset = row.rect.xMax - UiLayoutUtils.GetLocalRect(subject, row).xMax;
            Assert.That(actualRightInset, Is.EqualTo(ListViewMetrics.Default.LabelRightMargin).Within(0.5f));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EntriesWithAndWithoutADeviceName_TheYamlFileRowLayoutIsCorrect()
        {
            // The map (not the metadata's frozen deviceName) supplies the secondary label, so the
            // "with a device name" row needs its device unique identifier mapped.
            var entryWithDevice = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "Stale Alpha",
                deviceUniqueIdentifier: "device-a");
            var entryWithoutDevice = await CreateEntryWithoutMetadataAsync(_config);
            _config.Backend = new SpyBackend { DeviceNameMapResult = new[] { ("device-a", "DeviceAlpha") } };
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entryWithDevice, entryWithoutDevice });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var rowA = (await FindRowAsync(entryWithDevice)).GetComponent<RectTransform>();
            var subjectARect = UiLayoutUtils.GetLocalRect(GetLabelRect(rowA.gameObject, "PrimaryLabel"), rowA);
            var deviceARect = UiLayoutUtils.GetLocalRect(GetLabelRect(rowA.gameObject, "SecondaryLabel"), rowA);
            var rowARect = UiLayoutUtils.GetLocalRect(rowA, rowA);

            var rowB = (await FindRowAsync(entryWithoutDevice)).GetComponent<RectTransform>();
            var subjectBRect = UiLayoutUtils.GetLocalRect(GetLabelRect(rowB.gameObject, "PrimaryLabel"), rowB);
            var deviceBRect = UiLayoutUtils.GetLocalRect(GetLabelRect(rowB.gameObject, "SecondaryLabel"), rowB);
            var rowBRect = UiLayoutUtils.GetLocalRect(rowB, rowB);

            Assert.That(subjectARect.Overlaps(deviceARect), Is.False,
                "row with a device name: the labels must not overlap");
            Assert.That(UiLayoutUtils.IsWithin(subjectARect, rowARect), Is.True,
                "row with a device name: the subject label must be within the row");
            Assert.That(UiLayoutUtils.IsWithin(deviceARect, rowARect), Is.True,
                "row with a device name: the device name label must be within the row");
            Assert.That(subjectBRect.Overlaps(deviceBRect), Is.False,
                "row without a device name: the labels must not overlap");
            Assert.That(UiLayoutUtils.IsWithin(subjectBRect, rowBRect), Is.True,
                "row without a device name: the subject label must be within the row");
            Assert.That(UiLayoutUtils.IsWithin(deviceBRect, rowBRect), Is.True,
                "row without a device name: the device name label must be within the row");

            // teardown
            await Click("CloseButton");
        }

        // --- Visual verification ---

        [Test]
        [Category("VisualVerification")]
        [Description(
            "Verify the screenshots from the following perspectives: the toggled row's checkmark is clearly visible and the untoggled rows' are not; each row is a single line with the subject at the left after the toggle and the mapped device name right-aligned at the right edge, both legible and not clipped; the device name occupies only the width its text needs, and a row whose device is not in the map shows its subject spanning to the right edge with no empty gap; the list background is white; the Select all and Deselect all buttons sit above the list aligned left and are legible; bottom buttons ordered left to right Close, Edit, Delete; no overlap between the select buttons, the list, and the bottom button row; text/background contrast; font size, style and family consistent with the other dialogs and no missing glyphs")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersTheYamlFileListWithToggles()
        {
            var entryA = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "Stale Alpha",
                deviceUniqueIdentifier: "device-a");
            var entryB = await CreateEntryWithMetadataAsync(_config, "Beta Capture", "Stale Beta",
                deviceUniqueIdentifier: "device-b");
            var entryWithoutDevice = await CreateEntryWithoutMetadataAsync(_config);
            _config.Backend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-a", "DeviceAlpha"), ("device-b", "DeviceBeta") },
            };
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entryA, entryB, entryWithoutDevice });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ToggleRowAsync(entryB);
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "Verify the screenshots from the following perspectives: every fully visible row shows a subject and a device name, legible and not clipped, with no blank rows and no row showing another row's text; rows at the viewport edges are cut off at the list boundary with nothing drawn outside the list area; a vertical scrollbar runs along the list's right edge without overlapping the row content, and its handle sits around the middle of the track reflecting the mid-list scroll position; text/background contrast; font size, style and family consistent across all rows and no missing glyphs")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ManyYamlEntriesScrolledDown_RendersTheRecycledRows()
        {
            var entries = await CreateEntriesWithMetadataAsync(_config, 30);
            _config.Backend = new SpyBackend
            {
                DeviceNameMapResult = Enumerable.Range(0, 30)
                    .Select(i => ($"device-{i:00}", $"Device{i:00}")).ToArray(),
            };
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), "YamlFileScroll"), reachable: false);
            var scroll = scrollResult.GameObject.GetComponent<ScrollRect>();
            scroll.verticalNormalizedPosition = 0.5f;
            await Awaitable.NextFrameAsync(); // the recycled rows rebind on the scroll change

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "Verify the screenshots from the following perspectives: dialog within screen bounds, no vertical overflow; bottom buttons ordered left→right Close, Edit, Delete; no overlap; text/background contrast")]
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

        // --- Delete: backend integration helpers ---

        private async Task<(string YamlPath, string MetaPath)> CreateCaptureFile(string deviceUniqueIdentifier,
            bool uploaded)
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");
            _config = new Config
                { DirectoryPath = Path.GetDirectoryName(yamlPath) ?? string.Empty, FilePath = yamlPath };
            var metaPath = _config.MetadataPath;
            await File.WriteAllTextAsync(metaPath,
                BuildMetaYaml(deviceUniqueIdentifier: deviceUniqueIdentifier, uploaded: uploaded));
            return (yamlPath, metaPath);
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

        // --- Download button ---

        [Test]
        [Category("Acceptance")]
        [TestCase(true)]
        [TestCase(false)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_DownloadButtonIsNotInTheDialog(bool hasBackend)
        {
            if (hasBackend)
            {
                _config.Backend = new SpyBackend();
            }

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

            Assert.That(downloadCaughtEx, Is.Not.Null, "DownloadButton should not exist in ManageDialog");

            // teardown
            await Click("CloseButton");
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

            await ToggleRowAsync(RowNameOf(yamlPath));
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

            await ToggleRowAsync(RowNameOf(yamlPath));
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

            await ToggleRowAsync(RowNameOf(yamlPath));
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

            await ToggleRowAsync(RowNameOf(yamlPath));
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

            await ToggleRowAsync(RowNameOf(yamlPath));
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
    }
}
