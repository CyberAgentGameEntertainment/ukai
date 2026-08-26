// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.Datastore;
using Ukai.Internals;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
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
            _config = new Config
                { TagCandidates = new TagCandidateCache() }; // isolate from the process-wide Shared instance
            _config.FilePath = PathHelper.CreateTemporaryFilePath("yaml");
            // CaptureDataTransfer.UploadAsync reads this file for real when Uploaded is false, so a
            // reserved-but-empty path (as PathHelper leaves it) would throw FileNotFoundException.
            File.WriteAllText(_config.FilePath, "---\n!NoteAction\n");
        }

        [TearDown]
        public void TearDown()
        {
            _sut?.Dispose();
            _sut = null;
            UkaiCanvas.DisposeInstance();

            if (File.Exists(_config.FilePath)) File.Delete(_config.FilePath);
            var metaPath = Config.GetMetadataPath(_config.FilePath);
            if (File.Exists(metaPath)) File.Delete(metaPath);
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

        private static async UniTask<GameObject> FindTagButtonAsync(string tag, bool interactable = true)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: $"Tag:{tag}");
            var finderResult = interactable
                ? await s_finder.FindByMatcherAsync(matcher, interactable: true)
                : await s_finder.FindByMatcherAsync(matcher, reachable: false);
            return finderResult.GameObject;
        }

        private static async UniTask<Rect> FindLocalRectAsync(Type componentType, string name,
            RectTransform reference)
        {
            var result = await s_finder.FindByMatcherAsync(new ComponentMatcher(componentType, name),
                reachable: false);
            return UiLayoutUtils.GetLocalRect(result.GameObject.GetComponent<RectTransform>(), reference);
        }

        private static async UniTask AssertTagButtonNotFoundAsync(string tag)
        {
            Exception? caughtEx = null;
            try
            {
                await s_shortFinder.FindByMatcherAsync(new ComponentMatcher(typeof(Button), $"Tag:{tag}"),
                    reachable: false);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, $"Tag '{tag}' should not be displayed");
        }

        private static async UniTask AddTagViaDialogAsync(string tag)
        {
            await Click("AddTagButton");
            await Awaitable.NextFrameAsync();
            await TextInput("TagName", tag);
            await Click("AddButton");
            await Awaitable.NextFrameAsync();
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
        public async Task BackendSetAndUploadedFlagOn_UploadToggleInitiallyOnAndNotInteractable()
        {
            _config.Backend = new SpyBackend();
            _metadata.Uploaded = true;
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var toggleResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Toggle), "Upload"), reachable: false);
            var toggle = toggleResult.GameObject.GetComponent<Toggle>();
            Assert.That(toggle.isOn, Is.True, "toggle is on");
            Assert.That(toggle.interactable, Is.False, "toggle is locked so uploaded data always re-uploads");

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
            _metadata.CaptureConditions = new InitializeAction
                { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await resultTask;

            Assert.That(spyBackend.WasUploadCaptureDataAsyncCalled, Is.True);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithUploadToggleOnAndOwnDeviceData_DoesNotShowConfirmDialog()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction
                { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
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
            Assert.That(confirmResult.GameObject, Is.Not.Null,
                "ConfirmDialog should appear for missing device identifier");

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

            Assert.That(spyBackend.WasUploadCaptureDataAsyncCalled, Is.True);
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

            Assert.That(spyBackend.WasUploadCaptureDataAsyncCalled, Is.False);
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
            _metadata.CaptureConditions = new InitializeAction
                { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            // Upload toggle left in its default (off) state.
            await Click("SaveButton");
            await resultTask;

            Assert.That(spyBackend.WasUploadCaptureDataAsyncCalled, Is.False);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithUploadedFlagOnAndOwnDeviceData_UploadsAndKeepsUploadedFlagOnInSavedMetadata()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.Uploaded = true;
            _metadata.CaptureConditions = new InitializeAction
                { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            // The toggle is locked ON for uploaded data, so saving always re-uploads.
            await Click("SaveButton");
            await resultTask;

            Assert.That(spyBackend.WasUploadCaptureDataAsyncCalled, Is.True, "re-upload was called");
            Assert.That(File.Exists(_config.MetadataPath), Is.True, "metadata file exists");
            var deserialized =
                _config.DeserializeFromString<Metadata>(await File.ReadAllTextAsync(_config.MetadataPath));
            Assert.That(deserialized.Uploaded, Is.True, "uploaded flag kept on");

            if (File.Exists(_config.MetadataPath)) File.Delete(_config.MetadataPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveAndReplayWithUploadToggleOn_CallsUploadAsync()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction
                { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveAndReplayButton");
            await resultTask;

            Assert.That(spyBackend.WasUploadCaptureDataAsyncCalled, Is.True);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UploadFails_LogsErrorAndReturnsSave()
        {
            var spyBackend = new SpyBackend { UploadCaptureDataAsyncException = new BackendException("upload failed") };
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction
                { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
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

            Assert.That(result, Is.EqualTo(MetadataDialogResult.Save),
                "dialog should still resolve as Save since metadata is saved locally");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UploadInProgress_ActionButtonsAreNotInteractable()
        {
            var spyBackend = new SpyBackend { UploadGate = new UniTaskCompletionSource() };
            _config.Backend = spyBackend;
            _metadata.CaptureConditions = new InitializeAction
                { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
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
        [Description(
            "After running this test, verify the screenshots from the following perspectives: upload toggle visible within the dialog, no overlap with other controls, correct visibility state, toggle label / background contrast")]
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

            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(cancelRt, bgRt), bgRect), Is.True,
                "CancelButton must fit within dialog width");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(saveRt, bgRt), bgRect), Is.True,
                "SaveButton must fit within dialog width");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(saveAndReplayRt, bgRt), bgRect), Is.True,
                "SaveAndReplayButton must fit within dialog width");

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

            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(cancelRt, bgRt), bgRect), Is.True,
                "CancelButton must fit within dialog width");
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(saveRt, bgRt), bgRect), Is.True,
                "SaveButton must fit within dialog width");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: bottom action buttons ordered left→right Cancel, Save, Save and Replay; all 3 visible within dialog width; no overlap; text/background contrast")]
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
        [Description(
            "After running this test, verify the screenshots from the following perspectives: bottom action buttons ordered left→right Cancel, Save; Save and Replay hidden; no overlap; text/background contrast")]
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

        // --- Tags section ---

        [TestCase(false)]
        [TestCase(true)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TagsSectionIsVisible(bool hasBackend)
        {
            _config.Backend = hasBackend ? new SpyBackend() : null;
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var labelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "TagsLabel"), reachable: false);
            Assert.That(labelResult.GameObject, Is.Not.Null, "Tags section label should be displayed");

            var addButtonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), interactable: true);
            Assert.That(addButtonResult.GameObject, Is.Not.Null, "add-tag button should be displayed");

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheAddTagButtonLabelIsPlusSign()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var addButtonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), interactable: true);
            Assert.That(addButtonResult.GameObject.GetComponentInChildren<Text>().text, Is.EqualTo("+"));

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task MetadataWithTags_EachAssignedTagIsDisplayedAsClickableText()
        {
            _metadata.Tags = new List<string> { "regression", "ios" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var regressionTag = await FindTagButtonAsync("regression");
            Assert.That(regressionTag, Is.Not.Null);
            var iosTag = await FindTagButtonAsync("ios");
            Assert.That(iosTag, Is.Not.Null);

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickAssignedTag_ShowsARemovalConfirmDialog()
        {
            _metadata.Tags = new List<string> { "regression" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("Tag:regression");
            await Awaitable.NextFrameAsync();

            var confirmResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "ConfirmButton"), interactable: true);
            Assert.That(confirmResult.GameObject, Is.Not.Null, "removal confirm dialog should appear");
            var messageResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Message"), reachable: false);
            Assert.That(messageResult.GameObject.GetComponent<Text>().text, Does.Contain("regression"));

            // teardown
            await Click("DismissButton");
            await Awaitable.NextFrameAsync();
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagRemovalConfirmed_TheTagIsNoLongerDisplayed()
        {
            _metadata.Tags = new List<string> { "regression" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("Tag:regression");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            await AssertTagButtonNotFoundAsync("regression");

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagRemovalDismissed_TheTagIsStillDisplayed()
        {
            _metadata.Tags = new List<string> { "regression" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("Tag:regression");
            await Awaitable.NextFrameAsync();
            await Click("DismissButton");
            await Awaitable.NextFrameAsync();

            var tag = await FindTagButtonAsync("regression");
            Assert.That(tag, Is.Not.Null);

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickAddTagButton_ShowsTheAddTagDialog()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("AddTagButton");
            await Awaitable.NextFrameAsync();

            // AddButton is non-interactable on open with blank input (TagRules.CanAdd), so its
            // presence -- not its interactable state -- is what proves the dialog opened.
            var addButtonResult = await s_shortFinder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddButton"), reachable: false);
            Assert.That(addButtonResult.GameObject, Is.Not.Null, "AddTagDialog should be displayed");

            // teardown
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagAddedFromTheAddTagDialog_TheTagIsDisplayedInTheFlow()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("crash-on-boot");

            var tag = await FindTagButtonAsync("crash-on-boot");
            Assert.That(tag, Is.Not.Null);

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithTags_WritesThoseTagsToTheMetadataFile()
        {
            _metadata.Tags = new List<string> { "regression" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("ios");
            await Click("SaveButton");
            await resultTask;

            var deserialized =
                _config.DeserializeFromString<Metadata>(await File.ReadAllTextAsync(_config.MetadataPath));
            Assert.That(deserialized.Tags, Is.EquivalentTo(new[] { "regression", "ios" }));

            if (File.Exists(_config.MetadataPath)) File.Delete(_config.MetadataPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithTagsAddedInSequence_WritesTheTagsInInsertionOrder()
        {
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("second-tag");
            await AddTagViaDialogAsync("first-tag");
            await Click("SaveButton");
            await resultTask;

            var deserialized =
                _config.DeserializeFromString<Metadata>(await File.ReadAllTextAsync(_config.MetadataPath));
            Assert.That(deserialized.Tags, Is.EqualTo(new[] { "second-tag", "first-tag" }));

            if (File.Exists(_config.MetadataPath)) File.Delete(_config.MetadataPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithAllTagsRemoved_WritesNullTagsToTheMetadataFile()
        {
            _metadata.Tags = new List<string> { "regression" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("Tag:regression");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();
            await Click("SaveButton");
            await resultTask;

            var deserialized =
                _config.DeserializeFromString<Metadata>(await File.ReadAllTextAsync(_config.MetadataPath));
            Assert.That(deserialized.Tags, Is.Null);

            if (File.Exists(_config.MetadataPath)) File.Delete(_config.MetadataPath);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CancelAfterEditingTags_LeavesTheSuppliedMetadataTagsUnchanged()
        {
            _metadata.Tags = new List<string> { "regression" };
            var tagsBeforeDialog = new List<string>(_metadata.Tags);
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("ios");
            await Click("CancelButton");
            await resultTask;

            Assert.That(_metadata.Tags, Is.EqualTo(tagsBeforeDialog));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UploadInProgress_TagCellsAndTheAddTagButtonAreNotInteractable()
        {
            var spyBackend = new SpyBackend { UploadGate = new UniTaskCompletionSource() };
            _config.Backend = spyBackend;
            _metadata.Tags = new List<string> { "regression" };
            _metadata.CaptureConditions = new InitializeAction
                { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();

            var tagResult = await s_shortFinder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "Tag:regression"), reachable: false);
            Assert.That(tagResult.GameObject.GetComponent<Button>().interactable, Is.False,
                "tag cell should be non-interactable while uploading");
            var addButtonResult = await s_shortFinder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), reachable: false);
            Assert.That(addButtonResult.GameObject.GetComponent<Button>().interactable, Is.False,
                "add-tag button should be non-interactable while uploading");

            // teardown
            spyBackend.UploadGate!.TrySetResult();
            await resultTask;
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task UploadSucceedsWithTags_ThoseTagsAreListedAsCandidatesInASubsequentAddTagDialog()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _metadata.Tags = new List<string> { "regression" };
            _metadata.CaptureConditions = new InitializeAction
                { DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Toggle("Upload", true);
            await Click("SaveButton");
            await resultTask;

            using var addTagDialog = new AddTagDialog(_config);
            addTagDialog.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            var candidateResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "Candidate:regression"), reachable: false);
            Assert.That(candidateResult.GameObject, Is.Not.Null);

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SaveWithoutUpload_TheTagsAreNotListedAsCandidatesInASubsequentAddTagDialog()
        {
            _config.Backend = new SpyBackend();
            _metadata.Tags = new List<string> { "regression" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            // Upload toggle left off.
            await Click("SaveButton");
            await resultTask;

            using var addTagDialog = new AddTagDialog(_config);
            addTagDialog.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            Exception? caughtEx = null;
            try
            {
                await s_shortFinder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), "Candidate:regression"), reachable: false);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "a merely-saved (not uploaded) tag should not become a candidate");

            // teardown
            await Click("CancelButton");
        }

        // --- Tags section: layout ---

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagsFitInOneRow_AllTagCellsAndTheAddTagButtonAreWithinTheDialogBackground()
        {
            _metadata.Tags = new List<string> { "regression" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();
            var bgRect = UiLayoutUtils.GetLocalRect(bgRt, bgRt);

            var tagRt = (await FindTagButtonAsync("regression")).GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(tagRt, bgRt), bgRect), Is.True);

            var addButtonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), interactable: true);
            var addButtonRt = addButtonResult.GameObject.GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(addButtonRt, bgRt), bgRect), Is.True);

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task MetadataWithTags_EachTagCellRendersItsFullTagText()
        {
            _metadata.Tags = new List<string> { "regression", "ios", "crash-on-boot" };
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            foreach (var tag in _metadata.Tags)
            {
                var tagText = (await FindTagButtonAsync(tag, interactable: false)).GetComponent<Text>();
                Assert.That(tagText.cachedTextGenerator.characterCountVisible, Is.EqualTo(tagText.text.Length),
                    $"tag cell '{tag}' must render all of its characters");
                // Guards against a future fix that switches TagLinkCell's Text to Overflow instead of
                // correctly sizing the cell -- that would also stop dropping characters, but would let the
                // rendered glyphs spill past the cell's own rect into whatever sits next to it.
                Assert.That(tagText.preferredWidth, Is.LessThanOrEqualTo(tagText.rectTransform.rect.width),
                    $"tag cell '{tag}' text must fit within its own cell width");
            }

            // teardown
            await Click("SaveButton");
        }

        private static List<string> CreateManyTags(int count) =>
            Enumerable.Range(0, count).Select(i => $"generated-tag-number-{i:00}").ToList();

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagsWrapToMultipleRows_VisibleTagCellsAndTheAddTagButtonAreWithinTheDialogBackground()
        {
            _metadata.Tags = CreateManyTags(20);
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();
            var bgRect = UiLayoutUtils.GetLocalRect(bgRt, bgRt);

            // Only the cells intersecting the tag scroll viewport are visible; cells scrolled past it
            // are masked, so geometric assertions on them would test nothing the user can see (TagFlow
            // caps growth at TagFlowMetrics.Default.MaxVisibleRows and scrolls the rest -- see TagFlow.cs).
            var tagScrollRect = await FindLocalRectAsync(typeof(ScrollRect), "TagFlowScroll", bgRt);
            var anyTagVisible = false;
            foreach (var tag in _metadata.Tags)
            {
                var tagRt = (await FindTagButtonAsync(tag, interactable: false)).GetComponent<RectTransform>();
                var tagRect = UiLayoutUtils.GetLocalRect(tagRt, bgRt);
                if (tagRect.Overlaps(tagScrollRect))
                {
                    anyTagVisible = true;
                    Assert.That(UiLayoutUtils.IsWithin(tagRect, bgRect), Is.True,
                        $"tag cell '{tag}' must fit within the dialog background");
                }
            }

            Assume.That(anyTagVisible, Is.True, "at least one tag cell should be visible in the tag area");

            var addButtonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), reachable: false);
            var addButtonRt = addButtonResult.GameObject.GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(addButtonRt, bgRt), bgRect), Is.True);

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagsWrapToMultipleRows_NoTagCellOverlapsAnotherTagCell()
        {
            _metadata.Tags = CreateManyTags(20);
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();

            var tagRects = new List<Rect>();
            foreach (var tag in _metadata.Tags)
            {
                var tagRt = (await FindTagButtonAsync(tag, interactable: false)).GetComponent<RectTransform>();
                tagRects.Add(UiLayoutUtils.GetLocalRect(tagRt, bgRt));
            }

            for (var i = 0; i < tagRects.Count; i++)
            {
                for (var j = i + 1; j < tagRects.Count; j++)
                {
                    Assert.That(tagRects[i].Overlaps(tagRects[j]), Is.False,
                        $"tag cell {i} must not overlap tag cell {j}");
                }
            }

            // teardown
            await Click("SaveButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagsWrapToMultipleRows_TheUploadToggleAndActionButtonsRemainWithinTheDialogBackground()
        {
            _config.Backend = new SpyBackend();
            _metadata.Tags = CreateManyTags(20);
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config, MetadataDialogMode.New);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();
            var bgRect = UiLayoutUtils.GetLocalRect(bgRt, bgRt);

            var toggleResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Toggle), "Upload"), interactable: true);
            var toggleRt = toggleResult.GameObject.GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(toggleRt, bgRt), bgRect), Is.True);

            foreach (var buttonName in new[] { "CancelButton", "SaveButton", "SaveAndReplayButton" })
            {
                var buttonResult = await s_finder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), buttonName), interactable: true);
                var buttonRt = buttonResult.GameObject.GetComponent<RectTransform>();
                Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(buttonRt, bgRt), bgRect), Is.True,
                    $"'{buttonName}' must fit within the dialog background");
            }

            // teardown
            await Click("SaveButton");
        }

        // --- Tags section: visual verification ---

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: the Tags section sits between the Description field and the Upload toggle; assigned tags render as link-styled text (blue with an underline) distinguishable from plain labels; the add-tag button sits at the end of the tag flow; no overlap between elements; tag text/background contrast; typography (font size, style, family) consistent with the other dialog labels and no missing glyphs")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task MetadataWithTags_RendersTheTagsSection()
        {
            _config.Backend = new SpyBackend();
            _metadata.Tags = new List<string> { "regression", "ios", "crash-on-boot" };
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
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: tag rows wrap within the dialog width with even row spacing; the dialog grew to accommodate the extra rows; no clipping or overlap of tag cells; the add-tag button participates in the flow; controls below the tag flow remain fully visible; text/background contrast")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagsWrapToMultipleRows_RendersWrappedTagRows()
        {
            _metadata.Tags = CreateManyTags(20);
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("SaveButton");
        }
    }
}
