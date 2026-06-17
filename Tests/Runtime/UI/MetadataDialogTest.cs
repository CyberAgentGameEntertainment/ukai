// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.Datastore;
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
    public sealed class MetadataDialogTest : IDisposable
    {
        private static readonly GameObjectFinder s_finder = new(2.0D);
        private static readonly GameObjectFinder s_shortFinder = new(0.5D);

        private Metadata _metadata;
        private Config _config;
        private MetadataDialog _sut;

        public void Dispose()
        {
            _sut?.Dispose();
            _sut = null;
        }

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            _metadata = new Metadata();
            _config = new Config();
            _config.FilePath = PathHelper.CreateTemporaryFilePath("yaml");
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

        private static async UniTask TextInput(string name, string value)
        {
            var matcher = new ComponentMatcher(componentType: typeof(InputField), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher);
            Assume.That(finderResult.GameObject, Is.Not.Null, $"InputField '{name}' not found");

            var inputOperator = new UguiTextInputOperator();
            await inputOperator.OperateAsync(finderResult.GameObject, value, CancellationToken.None);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_NewMode_ShowsSaveAndReplaySaveCancel()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var saveAndReplayResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveAndReplayButton"), interactable: true);
            Assert.That(saveAndReplayResult.GameObject, Is.Not.Null,
                "SaveAndReplayButton should be visible in New mode");

            var saveResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), interactable: true);
            Assert.That(saveResult.GameObject, Is.Not.Null, "SaveButton should be visible in New mode");

            var cancelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CancelButton"), interactable: true);
            Assert.That(cancelResult.GameObject, Is.Not.Null, "CancelButton should be visible in New mode");

            // teardown
            await Click("SaveButton");
        }

        [TestCase(MetadataDialogMode.Edit)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_EditMode_HidesSaveAndReplay(object mode)
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, (MetadataDialogMode)mode);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Exception caughtEx = null;
            try
            {
                await s_shortFinder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), "SaveAndReplayButton"), interactable: true);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "SaveAndReplayButton should not be visible in Edit mode");

            var saveResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), interactable: true);
            Assert.That(saveResult.GameObject, Is.Not.Null, "SaveButton should be visible in Edit mode");

            var cancelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CancelButton"), interactable: true);
            Assert.That(cancelResult.GameObject, Is.Not.Null,
                "CancelButton should be visible in Edit mode");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_UploadButton_DoesNotExist()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Exception caughtEx = null;
            try
            {
                await s_shortFinder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), "UploadButton"));
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "UploadButton should not exist in MetadataDialog prefab");

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickSave_WritesMetadataAndReturnsSave()
        {
            const string expectedTitle = "My Capture";
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("Title", expectedTitle);
            await Click("SaveButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(MetadataDialogResult.Save));
            Assert.That(File.Exists(_config.MetadataPath), Is.True,
                "Metadata file should be written on Save");

            if (File.Exists(_config.MetadataPath)) File.Delete(_config.MetadataPath);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickSaveAndReplay_WritesMetadataAndReturnsSaveAndReplay()
        {
            const string expectedTitle = "Replay Me";
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("Title", expectedTitle);
            await Click("SaveAndReplayButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(MetadataDialogResult.SaveAndReplay));
            Assert.That(File.Exists(_config.MetadataPath), Is.True,
                "Metadata file should be written on SaveAndReplay");

            if (File.Exists(_config.MetadataPath)) File.Delete(_config.MetadataPath);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCancel_EditMode_DoesNotWriteMetadata()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.Edit);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("CancelButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(MetadataDialogResult.Cancel));
            Assert.That(File.Exists(_config.MetadataPath), Is.False,
                "Metadata should NOT be written when Cancel is clicked in Edit mode");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCancel_NewMode_ShowsConfirmDialog()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("CancelButton");
            await Awaitable.NextFrameAsync();

            var confirmResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "ConfirmButton"), interactable: true);
            Assert.That(confirmResult.GameObject, Is.Not.Null,
                "ConfirmDialog should appear when Cancel is clicked in New mode");

            // teardown: dismiss confirm, then save
            await Click("DismissButton");
            await Awaitable.NextFrameAsync();
            await Click("SaveButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_CancelDismissed_NewMode_StaysOpen()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("DismissButton");
            await Awaitable.NextFrameAsync();

            var saveResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), interactable: true);
            Assert.That(saveResult.GameObject, Is.Not.Null,
                "MetadataDialog should remain open after cancel is dismissed");

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NewMode_HeaderReadsEnterMetadata()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var titleResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "DialogTitle"), reachable: false);
            var actual = titleResult.GameObject.GetComponent<Text>().text;

            Assert.That(actual, Is.EqualTo("Enter Metadata"));

            // teardown
            await Click("SaveButton");
        }

        [TestCase(MetadataDialogMode.Edit)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EditMode_HeaderReadsEditMetadata(object mode)
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, (MetadataDialogMode)mode);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var titleResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "DialogTitle"), reachable: false);
            var actual = titleResult.GameObject.GetComponent<Text>().text;

            Assert.That(actual, Is.EqualTo("Edit Metadata"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NewMode_AllThreeActionButtonsFitWithinDialogWidth()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();

            var cancelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CancelButton"), interactable: true);
            var cancelRt = cancelResult.GameObject.GetComponent<RectTransform>();

            var saveResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), interactable: true);
            var saveRt = saveResult.GameObject.GetComponent<RectTransform>();

            var saveAndReplayResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveAndReplayButton"), interactable: true);
            var saveAndReplayRt = saveAndReplayResult.GameObject.GetComponent<RectTransform>();

            var bgRect = UiLayoutUtils.GetLocalRect(bgRt, bgRt);

            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(cancelRt, bgRt), bgRect), Is.True, "CancelButton must fit within dialog width");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(saveRt, bgRt), bgRect), Is.True, "SaveButton must fit within dialog width");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(saveAndReplayRt, bgRt), bgRect), Is.True, "SaveAndReplayButton must fit within dialog width");

            // teardown
            await Click("SaveButton");
        }

        [TestCase(MetadataDialogMode.Edit)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EditMode_TwoActionButtonsFitWithinDialogWidth(object mode)
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, (MetadataDialogMode)mode);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();

            var cancelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CancelButton"), interactable: true);
            var cancelRt = cancelResult.GameObject.GetComponent<RectTransform>();

            var saveResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), interactable: true);
            var saveRt = saveResult.GameObject.GetComponent<RectTransform>();

            var bgRect = UiLayoutUtils.GetLocalRect(bgRt, bgRt);

            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(cancelRt, bgRt), bgRect), Is.True, "CancelButton must fit within dialog width");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(saveRt, bgRt), bgRect), Is.True, "SaveButton must fit within dialog width");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: bottom action buttons ordered left→right Cancel, Save, Save and Replay; all 3 visible within dialog width; no overlap; text/background contrast")]
        [TakeScreenshot]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NewMode_RendersActionButtonsCancelSaveSaveAndReplay()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();
        }

        [TestCase(MetadataDialogMode.Edit)]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: bottom action buttons ordered left→right Cancel, Save; Save and Replay hidden; no overlap; text/background contrast")]
        [TakeScreenshot]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EditMode_RendersActionButtonsCancelSaveOnly(object mode)
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, (MetadataDialogMode)mode);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();
        }
    }
}
