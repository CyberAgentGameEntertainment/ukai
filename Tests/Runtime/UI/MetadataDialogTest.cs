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
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools.Utils;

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
        public async Task Constructor_AfterCaptureMode_ShowsSaveAndReplaySaveCancel()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.AfterCapture);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var saveAndReplayResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveAndReplayButton"), interactable: true);
            Assert.That(saveAndReplayResult.GameObject, Is.Not.Null,
                "SaveAndReplayButton should be visible in AfterCapture mode");

            var saveResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), interactable: true);
            Assert.That(saveResult.GameObject, Is.Not.Null, "SaveButton should be visible in AfterCapture mode");

            var cancelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CancelButton"), interactable: true);
            Assert.That(cancelResult.GameObject, Is.Not.Null, "CancelButton should be visible in AfterCapture mode");

            // teardown
            await Click("SaveButton");
        }

        [TestCase(MetadataDialogMode.FromReplay)]
        [TestCase(MetadataDialogMode.FromManage)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_NonAfterCaptureMode_HidesSaveAndReplay(object mode)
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

            Assert.That(caughtEx, Is.Not.Null, "SaveAndReplayButton should not be visible in non-AfterCapture mode");

            var saveResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), interactable: true);
            Assert.That(saveResult.GameObject, Is.Not.Null, "SaveButton should be visible in non-AfterCapture mode");

            var cancelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CancelButton"), interactable: true);
            Assert.That(cancelResult.GameObject, Is.Not.Null,
                "CancelButton should be visible in non-AfterCapture mode");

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
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.AfterCapture);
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
        public async Task ShowDialogAsync_ClickCancel_FromReplay_DoesNotWriteMetadata()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.FromReplay);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("CancelButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(MetadataDialogResult.Cancel));
            Assert.That(File.Exists(_config.MetadataPath), Is.False,
                "Metadata should NOT be written when Cancel is clicked from FromReplay mode");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCancel_AfterCapture_ShowsConfirmDialog()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.AfterCapture);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("CancelButton");
            await Awaitable.NextFrameAsync();

            var confirmResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "ConfirmButton"), interactable: true);
            Assert.That(confirmResult.GameObject, Is.Not.Null,
                "ConfirmDialog should appear when Cancel is clicked in AfterCapture mode");

            // teardown: dismiss confirm, then save
            await Click("DismissButton");
            await Awaitable.NextFrameAsync();
            await Click("SaveButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_CancelDismissed_AfterCapture_StaysOpen()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.AfterCapture);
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
        public async Task AfterCaptureMode_HeaderReadsEnterMetadata()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.AfterCapture);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var titleResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "DialogTitle"), reachable: false);
            var actual = titleResult.GameObject.GetComponent<Text>().text;

            Assert.That(actual, Is.EqualTo("Enter Metadata"));

            // teardown
            await Click("SaveButton");
        }

        [TestCase(MetadataDialogMode.FromReplay)]
        [TestCase(MetadataDialogMode.FromManage)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NonAfterCaptureMode_HeaderReadsEditMetadata(object mode)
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
        public async Task AfterCaptureMode_AllThreeActionButtonsFitWithinDialogWidth()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.AfterCapture);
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

            var bgRect = GetLocalRect(bgRt, bgRt);

            Assert.That(IsWithin(GetLocalRect(cancelRt, bgRt), bgRect), Is.True, "CancelButton must fit within dialog width");
            Assert.That(IsWithin(GetLocalRect(saveRt, bgRt), bgRect), Is.True, "SaveButton must fit within dialog width");
            Assert.That(IsWithin(GetLocalRect(saveAndReplayRt, bgRt), bgRect), Is.True, "SaveAndReplayButton must fit within dialog width");

            // teardown
            await Click("SaveButton");
        }

        [TestCase(MetadataDialogMode.FromReplay)]
        [TestCase(MetadataDialogMode.FromManage)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NonAfterCaptureMode_TwoActionButtonsFitWithinDialogWidth(object mode)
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

            var bgRect = GetLocalRect(bgRt, bgRt);

            Assert.That(IsWithin(GetLocalRect(cancelRt, bgRt), bgRect), Is.True, "CancelButton must fit within dialog width");
            Assert.That(IsWithin(GetLocalRect(saveRt, bgRt), bgRect), Is.True, "SaveButton must fit within dialog width");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: bottom action buttons ordered left→right Cancel, Save, Save and Replay; all 3 visible within dialog width; no overlap; text/background contrast")]
        [TakeScreenshot]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task AfterCaptureMode_RendersActionButtonsCancelSaveSaveAndReplay()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.AfterCapture);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();
        }

        [TestCase(MetadataDialogMode.FromReplay)]
        [TestCase(MetadataDialogMode.FromManage)]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: bottom action buttons ordered left→right Cancel, Save; Save and Replay hidden; no overlap; text/background contrast")]
        [TakeScreenshot]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NonAfterCaptureMode_RendersActionButtonsCancelSaveOnly(object mode)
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
