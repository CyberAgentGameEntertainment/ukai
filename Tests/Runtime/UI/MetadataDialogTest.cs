// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using Ukai.TestUtils;
using UnityEngine;
using UnityEngine.TestTools;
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
        private MetadataDialog? _sut;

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

        private static async UniTask Toggle(string name, bool isOn)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Toggle), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null, $"Toggle '{name}' not found");

            var toggleOperator = new UguiToggleOperator();
            await toggleOperator.OperateAsync(finderResult.GameObject, isOn, finderResult.RaycastResult,
                CancellationToken.None);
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

            Exception? caughtEx = null;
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

        // --- Upload toggle: visibility / initial value ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendNotSet_UploadToggleIsHidden()
        {
            _config.Backend = null;
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Exception? caughtEx = null;
            try
            {
                await s_shortFinder.FindByMatcherAsync(new ComponentMatcher(typeof(Toggle), "Upload"));
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "Upload toggle should not be active when Backend is not set");

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSet_UploadToggleIsVisible()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var toggleResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Toggle), "Upload"), interactable: true);
            Assert.That(toggleResult.GameObject, Is.Not.Null, "Upload toggle should be visible when Backend is set");

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSetAndUploadedFlagOn_UploadToggleInitiallyOn()
        {
            _config.Backend = new SpyBackend();
            _metadata.Uploaded = true;
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var toggleResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Toggle), "Upload"), interactable: true);
            var toggle = toggleResult.GameObject.GetComponent<Toggle>();
            Assert.That(toggle.isOn, Is.True);

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSetAndUploadedFlagOff_UploadToggleInitiallyOff()
        {
            _config.Backend = new SpyBackend();
            _metadata.Uploaded = false;
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var toggleResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Toggle), "Upload"), interactable: true);
            var toggle = toggleResult.GameObject.GetComponent<Toggle>();
            Assert.That(toggle.isOn, Is.False);

            // teardown
            await Click("CancelButton");
        }

        // --- Save flow: upload toggle interaction ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithUploadToggleOnAndOwnDeviceData_CallsUploadAsync()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await resultTask;

            Assert.That(spyBackend.WasUploadAsyncCalled, Is.True);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithUploadToggleOnAndOwnDeviceData_DoesNotShowConfirmDialog()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();

            Exception? caughtEx = null;
            try
            {
                await s_shortFinder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), "ConfirmButton"), interactable: true);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "ConfirmDialog should not appear for own-device data");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithUploadToggleOnAndOtherDeviceData_ShowsConfirmDialog()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = "other-device-id" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();

            var confirmResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "ConfirmButton"), interactable: true);
            Assert.That(confirmResult.GameObject, Is.Not.Null, "ConfirmDialog should appear for other-device data");

            // teardown
            await Click("DismissButton");
            await Awaitable.NextFrameAsync();
        }

        [TestCase(null)]
        [TestCase("")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithUploadToggleOnAndMissingDeviceIdentifier_ShowsConfirmDialog(
            string? deviceUniqueIdentifier)
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = deviceUniqueIdentifier! };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();

            var confirmResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "ConfirmButton"), interactable: true);
            Assert.That(confirmResult.GameObject, Is.Not.Null, "ConfirmDialog should appear for missing device identifier");

            // teardown
            await Click("DismissButton");
            await Awaitable.NextFrameAsync();
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OtherDeviceUploadConfirmed_CallsUploadAsync()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = "other-device-id" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await resultTask;

            Assert.That(spyBackend.WasUploadAsyncCalled, Is.True);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OtherDeviceUploadDismissed_DoesNotCallUploadAsync()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = "other-device-id" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();
            await Click("DismissButton");
            await resultTask;

            Assert.That(spyBackend.WasUploadAsyncCalled, Is.False);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OtherDeviceUploadDismissed_SavesMetadataLocallyAndReturnsSave()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = "other-device-id" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();
            await Click("DismissButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(MetadataDialogResult.Save));
            Assert.That(File.Exists(_config.MetadataPath), Is.True);

            if (File.Exists(_config.MetadataPath)) File.Delete(_config.MetadataPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithUploadToggleOff_DoesNotCallUploadAsync()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.Uploaded = false;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            // Upload toggle left in its default (off) state.
            await Click("SaveButton");
            await resultTask;

            Assert.That(spyBackend.WasUploadAsyncCalled, Is.False);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithUploadToggleOffAndUploadedFlagOn_KeepsUploadedFlagOnInSavedMetadata()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.Uploaded = true;
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", false);
            await Click("SaveButton");
            await resultTask;

            Assert.That(File.Exists(_config.MetadataPath), Is.True);
            var deserialized = _config.DeserializeFromString<Metadata>(await File.ReadAllTextAsync(_config.MetadataPath));
            Assert.That(deserialized.Uploaded, Is.True);

            if (File.Exists(_config.MetadataPath)) File.Delete(_config.MetadataPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveAndReplayWithUploadToggleOn_CallsUploadAsync()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveAndReplayButton");
            await resultTask;

            Assert.That(spyBackend.WasUploadAsyncCalled, Is.True);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UploadFails_LogsErrorAndReturnsSave()
        {
            var spyBackend = new SpyBackend { UploadAsyncException = new BackendException("upload failed") };
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: upload failed"));

            await Toggle("Upload", true);
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();

            var errorResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            Assert.That(errorResult.GameObject, Is.Not.Null, "ErrorDialog should appear when upload fails");

            await Click("OkButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(MetadataDialogResult.Save), "dialog should still resolve as Save since metadata is saved locally");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UploadInProgress_ActionButtonsAreNotInteractable()
        {
            var spyBackend = new SpyBackend { UploadGate = new UniTaskCompletionSource() };
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();

            var saveResult = await s_shortFinder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), reachable: false);
            var saveButton = saveResult.GameObject.GetComponent<Button>();
            Assert.That(saveButton.interactable, Is.False, "SaveButton should be non-interactable while uploading");

            // teardown
            spyBackend.UploadGate!.TrySetResult();
            await resultTask;
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSet_UploadToggleFitsWithinDialogWidth()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();

            var toggleResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Toggle), "Upload"), interactable: true);
            var toggleRt = toggleResult.GameObject.GetComponent<RectTransform>();

            var bgRect = UiLayoutUtils.GetLocalRect(bgRt, bgRt);
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(toggleRt, bgRt), bgRect), Is.True,
                "Upload toggle must fit within dialog width");

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: upload toggle visible within the dialog, no overlap with other controls, correct visibility state, toggle label / background contrast")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSet_RendersUploadToggle()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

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
            _sut = new MetadataDialog(_metadata, _config);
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
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NewMode_RendersActionButtonsCancelSaveSaveAndReplay()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();
        }

        [TestCase(MetadataDialogMode.Edit)]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: bottom action buttons ordered left→right Cancel, Save; Save and Replay hidden; no overlap; text/background contrast")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EditMode_RendersActionButtonsCancelSaveOnly(object mode)
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, (MetadataDialogMode)mode);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();
        }
    }
}
