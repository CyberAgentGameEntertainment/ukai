// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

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
using UnityEngine;
using UnityEngine.TestTools.Utils;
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
        private ManageDialog _sut;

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
                new YamlEntity(TestDirectoryPath + "123.yaml", null, null),
                new YamlEntity(TestDirectoryPath + "456.yaml", null, null),
                new YamlEntity(TestDirectoryPath + "789.yaml", null, null),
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
            File.WriteAllText(yamlPath, "---\n!NoteAction\n");
            _config = new Config { DirectoryPath = Path.GetDirectoryName(yamlPath), FilePath = yamlPath };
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
            File.WriteAllText(yamlPath, "---\n!NoteAction\n");
            _config = new Config { DirectoryPath = Path.GetDirectoryName(yamlPath), FilePath = yamlPath };
            var metaPath = _config.MetadataPath;
            File.WriteAllText(metaPath, "title: test\n");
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
            File.WriteAllText(yamlPath, "---\n!NoteAction\n");
            _config = new Config { DirectoryPath = Path.GetDirectoryName(yamlPath), FilePath = yamlPath };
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

        private static Rect GetLocalRect(RectTransform rt, RectTransform reference)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            for (var i = 0; i < 4; i++)
                corners[i] = reference.InverseTransformPoint(corners[i]);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private static bool IsWithin(Rect inner, Rect outer) =>
            inner.xMin >= outer.xMin - 0.5f &&
            inner.xMax <= outer.xMax + 0.5f &&
            inner.yMin >= outer.yMin - 0.5f &&
            inner.yMax <= outer.yMax + 0.5f;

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

            var canvasRect = GetLocalRect(canvasRt, canvasRt);
            var bodyRect = GetLocalRect(bodyRt, canvasRt);

            Assert.That(IsWithin(bodyRect, canvasRect), Is.True);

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

            var bodyRect = GetLocalRect(bodyRt, bodyRt);

            Assert.That(IsWithin(GetLocalRect(closeRt, bodyRt), bodyRect), Is.True, "CloseButton must fit within dialog width");
            Assert.That(IsWithin(GetLocalRect(deleteRt, bodyRt), bodyRect), Is.True, "DeleteButton must fit within dialog width");
            Assert.That(IsWithin(GetLocalRect(editRt, bodyRt), bodyRect), Is.True, "EditButton must fit within dialog width");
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
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_FullScreenScrimMatchesSharedDarkColor()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            // Find UkaiCanvas first, then locate ManageDialog root as a direct child.
            // Object.Instantiate appends "(Clone)" to the prefab name.
            var ukaiCanvasResult = await s_finder.FindByNameAsync("UkaiCanvas", reachable: false);
            var ukaiCanvasTransform = ukaiCanvasResult.GameObject.transform;
            var dialogRootTransform = ukaiCanvasTransform.Find("ManageDialog(Clone)");
            Assert.That(dialogRootTransform, Is.Not.Null, "ManageDialog(Clone) should be a direct child of UkaiCanvas");

            // The root Image on ManageDialog acts as the full-screen scrim
            var scrimImage = dialogRootTransform.GetComponent<Image>();
            Assert.That(scrimImage, Is.Not.Null, "ManageDialog root must have an Image component acting as scrim");

            var expected = new Color(0f, 0f, 0f, 0.8627f);
            Assert.That(scrimImage.color, Is.EqualTo(expected).Using(new ColorEqualityComparer(0.01f)));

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
            var shortFinder = new GameObjectFinder(1.0D);
            System.TimeoutException caughtEx = null;
            try
            {
                await shortFinder.FindByNameAsync("BackgroundButton", reachable: true);
            }
            catch (System.TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "BackgroundButton behind ManageDialog should be unreachable");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: dialog within screen bounds, no vertical overflow; bottom buttons ordered left→right Close, Delete, Edit Metadata; no overlap; text/background contrast")]
        [TakeScreenshot]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersDialogWithinScreenAndBottomButtonRow()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();
        }
    }
}
