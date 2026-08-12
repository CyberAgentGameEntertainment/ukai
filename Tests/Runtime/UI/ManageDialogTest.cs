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
using Ukai.Internals;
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

        // --- YamlFile row helpers ---

        private static string RowName(YamlEntity entity) =>
            $"YamlFile:{Path.GetFileNameWithoutExtension(entity.YamlFilePath)}";

        private static async UniTask<GameObject> FindRowAsync(YamlEntity entity, bool interactable = true)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: RowName(entity));
            var finderResult = interactable
                ? await s_finder.FindByMatcherAsync(matcher, interactable: true)
                : await s_finder.FindByMatcherAsync(matcher, reachable: false);
            return finderResult.GameObject;
        }

        private static async UniTask ClickRowAsync(YamlEntity entity)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: RowName(entity));
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);

            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);
        }

        private static Color GetRowColor(GameObject row) => row.GetComponent<Image>().color;

        private static (string Subject, string DeviceName) GetRowTexts(GameObject row)
        {
            var texts = row.GetComponentsInChildren<Text>(true);
            return (
                texts.First(t => t.name == "Subject").text,
                texts.First(t => t.name == "DeviceName").text);
        }

        private static async UniTask<List<GameObject>> GetYamlFileRowsAsync()
        {
            var contentResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(RectTransform), "YamlFileContent"), reachable: false);
            var content = contentResult.GameObject.GetComponent<RectTransform>();

            var rows = new List<GameObject>();
            for (var i = 0; i < content.childCount; i++)
                rows.Add(content.GetChild(i).gameObject);
            return rows;
        }

        // --- Metadata fixture helpers (real files on disk; YamlEntity.ReadMetadata always reads from disk) ---

        private static string BuildDetailMetaYaml(string title, string deviceName, string? description,
            DateTime captureDateTime, int actionCount)
        {
            // Offset-less captureDateTime (VYaml's DateTimeFormatter parses it with DateTimeStyles.RoundtripKind,
            // so no timezone conversion applies -- keeps the expected formatted string independent of the
            // test-runner's local timezone). Formatted with InvariantCulture so the fixture's own year digits
            // do not shift under a non-Gregorian CurrentCulture.
            var captureDateTimeText =
                captureDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture);
            return $@"!Metadata
captureConditions: !InitializeAction
  schemaVersion: 6
  captureDateTime: {captureDateTimeText}
  deviceUniqueIdentifier: test-device-id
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
description: '{description}'
uploaded: false
";
        }

        private static async Task<YamlEntity> CreateEntryWithMetadataAsync(Config config, string title,
            string deviceName, string? description = null, DateTime captureDateTime = default, int actionCount = 0)
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");
            var metaPath = Config.GetMetadataPath(yamlPath);
            await File.WriteAllTextAsync(metaPath,
                BuildDetailMetaYaml(title, deviceName, description, captureDateTime, actionCount));
            return new YamlEntity(yamlPath, metaPath, config);
        }

        private static async Task<YamlEntity> CreateEntryWithoutMetadataAsync(Config config)
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");
            var metaPath = Config.GetMetadataPath(yamlPath); // deliberately never written
            return new YamlEntity(yamlPath, metaPath, config);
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

        // --- Detail texts: Description / CaptureDateTime ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SelectedEntryHasDescription_TheDescriptionTextShowsThatDescription()
        {
            var entry = await CreateEntryWithMetadataAsync(_config, "Title", "DeviceOne",
                description: "This capture reproduces the login crash");
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entry });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var descriptionResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Description"), reachable: false);

            Assert.That(descriptionResult.GameObject.GetComponent<Text>().text,
                Is.EqualTo("This capture reproduces the login crash"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SelectedEntryHasNoDescription_TheDescriptionTextIsEmpty()
        {
            var entry = await CreateEntryWithoutMetadataAsync(_config);
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entry });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var descriptionResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Description"), reachable: false);

            Assert.That(descriptionResult.GameObject.GetComponent<Text>().text, Is.Empty);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DescriptionLongerThanThreeLines_TheDescriptionTextShowsExactlyThreeLines()
        {
            var longDescription = string.Join(" ", Enumerable.Repeat("lorem ipsum capture description", 20));
            var entry = await CreateEntryWithMetadataAsync(_config, "Title", "DeviceOne",
                description: longDescription);
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entry });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var descriptionResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Description"), reachable: false);
            var descriptionText = descriptionResult.GameObject.GetComponent<Text>();

            Assert.That(descriptionText.cachedTextGenerator.lineCount, Is.EqualTo(3),
                "exactly three lines of the description should be rendered");
            Assert.That(descriptionText.cachedTextGenerator.characterCountVisible,
                Is.LessThan(descriptionText.text.Length),
                "the description text must actually be long enough to be truncated by the three-line cap");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SelectedEntryHasCaptureDateTime_TheCaptureDateTimeTextShowsThatDateTime()
        {
            var captureDateTime = new DateTime(2026, 1, 2, 3, 4, 5);
            var entry = await CreateEntryWithMetadataAsync(_config, "Title", "DeviceOne",
                captureDateTime: captureDateTime);
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entry });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var captureDateTimeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "CaptureDateTime"), reachable: false);

            Assert.That(captureDateTimeResult.GameObject.GetComponent<Text>().text,
                Is.EqualTo(MetadataDisplayRules.FormatCaptureDateTime(captureDateTime)));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SelectedEntryHasNoCaptureDateTime_TheCaptureDateTimeTextIsEmpty()
        {
            var entry = await CreateEntryWithoutMetadataAsync(_config);
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entry });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var captureDateTimeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "CaptureDateTime"), reachable: false);

            Assert.That(captureDateTimeResult.GameObject.GetComponent<Text>().text, Is.Empty);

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
        public async Task Shown_EachYamlFileRowShowsTheSubjectAndDeviceName()
        {
            var entryA = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "DeviceAlpha");
            var entryB = await CreateEntryWithMetadataAsync(_config, "Beta Capture", "DeviceBeta");
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entryA, entryB });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var rowA = await FindRowAsync(entryA, interactable: false);
            var rowB = await FindRowAsync(entryB, interactable: false);
            var (subjectA, deviceNameA) = GetRowTexts(rowA);
            var (subjectB, deviceNameB) = GetRowTexts(rowB);

            Assert.That(subjectA, Is.EqualTo("Alpha Capture"));
            Assert.That(deviceNameA, Is.EqualTo("DeviceAlpha"));
            Assert.That(subjectB, Is.EqualTo("Beta Capture"));
            Assert.That(deviceNameB, Is.EqualTo("DeviceBeta"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheYamlFileRowsDoNotShowTheActionCount()
        {
            var entry = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "DeviceAlpha",
                actionCount: 4126);
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entry });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var row = await FindRowAsync(entry, interactable: false);
            var (subject, deviceName) = GetRowTexts(row);

            Assert.That(subject, Does.Not.Contain("4126").And.Not.Contain("4,126"));
            Assert.That(deviceName, Does.Not.Contain("4126").And.Not.Contain("4,126"));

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

            var row = await FindRowAsync(entry, interactable: false);
            var (subject, deviceName) = GetRowTexts(row);

            Assert.That(subject, Is.EqualTo(Path.GetFileNameWithoutExtension(entry.YamlFilePath)));
            Assert.That(deviceName, Is.Empty);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ManyYamlEntries_TheYamlFileListIsScrollable()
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

            Assert.That(contentRt.rect.height, Is.GreaterThan(scrollRt.rect.height),
                "the yaml file list content must overflow the viewport, making the list scrollable");

            // teardown
            await Click("CloseButton");
        }

        // --- Row selection / highlight ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickTheSecondYamlFileRow_TheDetailTextsShowThatEntrysMetadata()
        {
            var entryA = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "DeviceAlpha",
                description: "First entry description", captureDateTime: new DateTime(2026, 1, 1, 0, 0, 0));
            var entryB = await CreateEntryWithMetadataAsync(_config, "Beta Capture", "DeviceBeta",
                description: "Second entry description", captureDateTime: new DateTime(2026, 2, 2, 12, 30, 0));
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entryA, entryB });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ClickRowAsync(entryB);
            await Awaitable.NextFrameAsync();

            var descriptionResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Description"), reachable: false);
            var captureDateTimeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "CaptureDateTime"), reachable: false);

            Assert.That(descriptionResult.GameObject.GetComponent<Text>().text,
                Is.EqualTo("Second entry description"));
            Assert.That(captureDateTimeResult.GameObject.GetComponent<Text>().text,
                Is.EqualTo(MetadataDisplayRules.FormatCaptureDateTime(new DateTime(2026, 2, 2, 12, 30, 0))));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickTheSecondYamlFileRow_TheClickedRowIsHighlighted()
        {
            var entries = TestYamlEntities();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ClickRowAsync(entries[1]);
            await Awaitable.NextFrameAsync();

            var clickedRow = await FindRowAsync(entries[1], interactable: false);
            var otherRow0 = await FindRowAsync(entries[0], interactable: false);
            var otherRow2 = await FindRowAsync(entries[2], interactable: false);

            Assert.That(GetRowColor(clickedRow), Is.Not.EqualTo(GetRowColor(otherRow0)));
            Assert.That(GetRowColor(clickedRow), Is.Not.EqualTo(GetRowColor(otherRow2)));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickTheSecondYamlFileRow_ThePreviouslySelectedFirstRowIsNotHighlighted()
        {
            var entries = TestYamlEntities();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ClickRowAsync(entries[1]);
            await Awaitable.NextFrameAsync();

            var firstRow = await FindRowAsync(entries[0], interactable: false);
            var thirdRow = await FindRowAsync(entries[2], interactable: false);

            Assert.That(GetRowColor(firstRow), Is.EqualTo(GetRowColor(thirdRow)),
                "the previously selected first row should share the unselected color with the other unselected rows");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PointerOverTheHighlightedYamlFileRow_TheRowStaysHighlighted()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var row = await FindRowAsync(TestYamlEntities()[0], interactable: false);
            var button = row.GetComponent<Button>();

            // No ready-made hover operator exists in com.nowsprinting.test-helper.ui (only concrete click
            // operators). Asserting the mechanism directly -- transition == None -- is what actually
            // guarantees Selectable.DoStateTransition cannot overwrite the manually-painted highlight color
            // while the pointer hovers the row.
            Assert.That(button.transition, Is.EqualTo(Selectable.Transition.None));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickTheSecondYamlFileRowThenClickEditButton_TheClickedEntryIsEdited()
        {
            var entries = TestYamlEntities();
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await ClickRowAsync(entries[1]);
            await Awaitable.NextFrameAsync();
            await Click("EditButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ManageDialogResult.Edit));
            Assert.That(_config.FilePath, Is.EqualTo(entries[1].YamlFilePath));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickAnotherYamlFileRowThenDeleteConfirmed_TheClickedEntrysFilesAreDeleted()
        {
            var entryA = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "DeviceAlpha");
            var entryB = await CreateEntryWithMetadataAsync(_config, "Beta Capture", "DeviceBeta");
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entryA, entryB });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ClickRowAsync(entryB);
            await Awaitable.NextFrameAsync();
            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            var entryBMetaPath = Config.GetMetadataPath(entryB.YamlFilePath);
            var entryAMetaPath = Config.GetMetadataPath(entryA.YamlFilePath);
            Assert.That(File.Exists(entryB.YamlFilePath), Is.False, "the clicked entry's YAML should be deleted");
            Assert.That(File.Exists(entryBMetaPath), Is.False, "the clicked entry's metadata should be deleted");
            Assert.That(File.Exists(entryA.YamlFilePath), Is.True, "the other entry's YAML should be kept");
            Assert.That(File.Exists(entryAMetaPath), Is.True, "the other entry's metadata should be kept");

            // teardown
            await Click("CloseButton");
            if (File.Exists(entryA.YamlFilePath)) File.Delete(entryA.YamlFilePath);
            if (File.Exists(entryAMetaPath)) File.Delete(entryAMetaPath);
        }

        // --- Preselection via Config.FilePath ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConfigFilePathMatchesAnEntry_ThatEntrysRowIsHighlighted()
        {
            var entries = TestYamlEntities();
            _config.FilePath = entries[1].YamlFilePath;
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var matchedRow = await FindRowAsync(entries[1], interactable: false);
            var otherRow0 = await FindRowAsync(entries[0], interactable: false);
            var otherRow2 = await FindRowAsync(entries[2], interactable: false);

            Assert.That(GetRowColor(matchedRow), Is.Not.EqualTo(GetRowColor(otherRow0)));
            Assert.That(GetRowColor(matchedRow), Is.Not.EqualTo(GetRowColor(otherRow2)));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConfigFilePathMatchesNoEntry_TheFirstRowIsHighlighted()
        {
            var entries = TestYamlEntities();
            _config.FilePath = TestDirectoryPath + "no-such-entry.yaml";
            _sut?.Dispose();
            _sut = new ManageDialog(_config, entries);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var firstRow = await FindRowAsync(entries[0], interactable: false);
            var otherRow1 = await FindRowAsync(entries[1], interactable: false);
            var otherRow2 = await FindRowAsync(entries[2], interactable: false);

            Assert.That(GetRowColor(firstRow), Is.Not.EqualTo(GetRowColor(otherRow1)));
            Assert.That(GetRowColor(firstRow), Is.Not.EqualTo(GetRowColor(otherRow2)));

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

            var deletedEntry = new YamlEntity(deletedYamlPath, Config.GetMetadataPath(deletedYamlPath), _config);
            await ClickRowAsync(deletedEntry);
            await Awaitable.NextFrameAsync();
            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            var rows = await GetYamlFileRowsAsync();

            Assert.That(rows.Select(r => r.name), Does.Not.Contain(RowName(deletedEntry)));
            Assert.That(rows, Has.Count.EqualTo(1));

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

            var editResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "EditButton"), reachable: false);
            var deleteResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "DeleteButton"), reachable: false);

            Assert.That(editResult.GameObject.GetComponent<Button>().interactable, Is.False);
            Assert.That(deleteResult.GameObject.GetComponent<Button>().interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NoYamlEntries_TheDetailTextsAreEmpty()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity>());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var descriptionResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Description"), reachable: false);
            var captureDateTimeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "CaptureDateTime"), reachable: false);

            Assert.That(descriptionResult.GameObject.GetComponent<Text>().text, Is.Empty);
            Assert.That(captureDateTimeResult.GameObject.GetComponent<Text>().text, Is.Empty);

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

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            var editResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "EditButton"), reachable: false);
            var deleteResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "DeleteButton"), reachable: false);

            Assert.That(editResult.GameObject.GetComponent<Button>().interactable, Is.False);
            Assert.That(deleteResult.GameObject.GetComponent<Button>().interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeleteTheOnlyEntryConfirmed_TheDetailTextsAreEmpty()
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

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            var descriptionResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Description"), reachable: false);
            var captureDateTimeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "CaptureDateTime"), reachable: false);

            Assert.That(descriptionResult.GameObject.GetComponent<Text>().text, Is.Empty);
            Assert.That(captureDateTimeResult.GameObject.GetComponent<Text>().text, Is.Empty);

            // teardown
            await Click("CloseButton");
        }

        // --- Layout: yaml file list and detail texts ---

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheYamlFileListAndDetailTextsFitWithinTheDialogBody()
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

            var descriptionResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Description"), reachable: false);
            var descriptionRt = descriptionResult.GameObject.GetComponent<RectTransform>();

            var captureDateTimeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "CaptureDateTime"), reachable: false);
            var captureDateTimeRt = captureDateTimeResult.GameObject.GetComponent<RectTransform>();

            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(scrollRt, bodyRt), bodyRect), Is.True,
                "the yaml file list must fit within the dialog body");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(descriptionRt, bodyRt), bodyRect), Is.True,
                "the description text must fit within the dialog body");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(captureDateTimeRt, bodyRt), bodyRect),
                Is.True, "the capture date-time text must fit within the dialog body");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheYamlFileListAndDetailTextsDoNotOverlapEachOther()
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

            var descriptionResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Description"), reachable: false);
            var descriptionRect = UiLayoutUtils.GetLocalRect(descriptionResult.GameObject.GetComponent<RectTransform>(),
                bodyRt);

            var captureDateTimeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "CaptureDateTime"), reachable: false);
            var captureDateTimeRect =
                UiLayoutUtils.GetLocalRect(captureDateTimeResult.GameObject.GetComponent<RectTransform>(), bodyRt);

            var buttonsResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(RectTransform), "Buttons"), reachable: false);
            var buttonsRect = UiLayoutUtils.GetLocalRect(buttonsResult.GameObject.GetComponent<RectTransform>(),
                bodyRt);

            Assert.That(scrollRect.Overlaps(descriptionRect), Is.False, "the list must not overlap the description");
            Assert.That(scrollRect.Overlaps(captureDateTimeRect), Is.False,
                "the list must not overlap the capture date-time text");
            Assert.That(scrollRect.Overlaps(buttonsRect), Is.False, "the list must not overlap the button row");
            Assert.That(descriptionRect.Overlaps(captureDateTimeRect), Is.False,
                "the description must not overlap the capture date-time text");
            Assert.That(descriptionRect.Overlaps(buttonsRect), Is.False,
                "the description must not overlap the button row");
            Assert.That(captureDateTimeRect.Overlaps(buttonsRect), Is.False,
                "the capture date-time text must not overlap the button row");

            // teardown
            await Click("CloseButton");
        }

        // --- Visual verification ---

        [Test]
        [Category("VisualVerification")]
        [Description(
            "Verify the screenshots from the following perspectives: the selected row's background is clearly distinguishable from the unselected rows; each row's subject and device name are legible and not clipped; the three-line description shows no partially clipped line; the capture date-time is legible; element positions within the dialog and no overlap between the list, the detail texts and the bottom button row; text/background contrast; font size, style and family consistent with the other dialogs and no missing glyphs")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersTheYamlFileListAndDetailTexts()
        {
            var entryA = await CreateEntryWithMetadataAsync(_config, "Alpha Capture", "DeviceAlpha",
                description: "This capture reproduces the login crash on first launch",
                captureDateTime: new DateTime(2026, 1, 2, 3, 4, 5));
            var entryB = await CreateEntryWithMetadataAsync(_config, "Beta Capture", "DeviceBeta",
                description: "Regression run for the checkout flow", captureDateTime: new DateTime(2026, 2, 3, 4, 5, 6));
            _sut?.Dispose();
            _sut = new ManageDialog(_config, new List<YamlEntity> { entryA, entryB });
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ClickRowAsync(entryB);
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CloseButton");
        }

        // --- Delete: backend integration helpers ---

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
    }
}
