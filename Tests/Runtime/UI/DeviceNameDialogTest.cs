// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Text.RegularExpressions;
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
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    [FocusGameView]
    public sealed class DeviceNameDialogTest : IDisposable
    {
        private const string PlayerPrefsKeyDeviceName = "ukai.ui.devicenamedialog.device-name";

        private static readonly GameObjectFinder s_finder = new(0.5D);

        private Config _config;
        private DeviceNameDialog? _sut;

        public void Dispose()
        {
            _sut?.Dispose();
            _sut = null;
        }

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            DeviceNameDialog.ClearPlayerPrefs();
            _config = new Config();
        }

        [TearDown]
        public void TearDown()
        {
            _sut?.Dispose();
            _sut = null;
            DeviceNameDialog.ClearPlayerPrefs();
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

        private static string? GetSavedDeviceNameFromPlayerPrefs()
        {
            return PlayerPrefs.HasKey(PlayerPrefsKeyDeviceName)
                ? PlayerPrefs.GetString(PlayerPrefsKeyDeviceName)
                : null;
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_NoSavedName_InputFieldInitialIsSystemDeviceName()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var inputResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField), "DeviceName"));
            var inputField = inputResult.GameObject.GetComponent<InputField>();

            Assert.That(inputField.text, Is.EqualTo(SystemInfo.deviceName));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_SavedNameExists_InputFieldInitialIsSavedName()
        {
            PlayerPrefs.SetString(PlayerPrefsKeyDeviceName, "Saved Device Name");
            PlayerPrefs.Save();
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var inputResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField), "DeviceName"));
            var inputField = inputResult.GameObject.GetComponent<InputField>();

            Assert.That(inputField.text, Is.EqualTo("Saved Device Name"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSave_SavesNameToPlayerPrefsAndCallsRegisterDeviceNameAsync()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("DeviceName", "New Device Name");
            await Click("SaveButton");
            await resultTask;

            Assert.That(GetSavedDeviceNameFromPlayerPrefs(), Is.EqualTo("New Device Name"));
            Assert.That(spyBackend.WasRegisterDeviceNameAsyncCalled, Is.True);
            Assert.That(spyBackend.RegisteredDeviceName, Is.EqualTo("New Device Name"));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSave_ReturnsSave()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("DeviceName", "New Device Name");
            await Click("SaveButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(DeviceNameDialogResult.Save));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickCancel_DoesNotCallRegisterDeviceNameAsync()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("DeviceName", "Ignored Name");
            await Click("CancelButton");
            await resultTask;

            Assert.That(spyBackend.WasRegisterDeviceNameAsyncCalled, Is.False);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickCancel_DoesNotChangeSavedName()
        {
            PlayerPrefs.SetString(PlayerPrefsKeyDeviceName, "Original Name");
            PlayerPrefs.Save();
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("DeviceName", "Ignored Name");
            await Click("CancelButton");
            await resultTask;

            Assert.That(GetSavedDeviceNameFromPlayerPrefs(), Is.EqualTo("Original Name"));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickCancel_ReturnsCancel()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("CancelButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(DeviceNameDialogResult.Cancel));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RegisterDeviceNameFails_ShowsErrorDialogAndReturnsSave()
        {
            var spyBackend = new SpyBackend
                { RegisterDeviceNameAsyncException = new BackendException("register failed") };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: register failed"));

            await TextInput("DeviceName", "New Device Name");
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();

            var errorResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            Assert.That(errorResult.GameObject, Is.Not.Null,
                "ErrorDialog should appear when registering the device name fails");

            await Click("OkButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(DeviceNameDialogResult.Save),
                "dialog should still resolve as Save since the name is saved locally");
            Assert.That(GetSavedDeviceNameFromPlayerPrefs(), Is.EqualTo("New Device Name"),
                "device name should remain saved in PlayerPrefs despite the backend failure");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CommunicationInProgress_ButtonsAreNotInteractable()
        {
            var spyBackend = new SpyBackend { RegisterDeviceNameGate = new UniTaskCompletionSource() };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SaveButton");
            await Awaitable.NextFrameAsync();

            var saveResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), reachable: false);
            Assert.That(saveResult.GameObject.GetComponent<Button>().interactable, Is.False,
                "SaveButton should be non-interactable while registering");

            // teardown
            spyBackend.RegisterDeviceNameGate!.TrySetResult();
            await Awaitable.NextFrameAsync();
        }

        // --- Backend gating: Save button ---

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSet_SaveButtonIsInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var saveResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), interactable: true);
            Assert.That(saveResult.GameObject, Is.Not.Null);

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendNotSet_SaveButtonIsNotInteractable()
        {
            _config.Backend = null;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var saveResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), reachable: false);
            Assert.That(saveResult.GameObject.GetComponent<Button>().interactable, Is.False,
                "SaveButton should not be interactable when Backend is not set");

            // teardown
            await Click("CancelButton");
        }

        [TestCase(true)]
        [TestCase(false)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_CancelButtonIsInteractable(bool hasBackend)
        {
            _config.Backend = hasBackend ? new SpyBackend() : null;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var cancelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CancelButton"), interactable: true);
            Assert.That(cancelResult.GameObject, Is.Not.Null, "CancelButton should be interactable");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "Verify the screenshots from the following perspectives: save button rendered in a disabled (grayed-out) state, cancel button rendered in an enabled state, save/cancel ordered left→right, label/background contrast, font size, style, and family consistent across both buttons, no missing glyphs (tofu/blank), no sprite distortion, bleeding, or unintended clipping")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendNotSet_RendersSaveButtonAsDisabled()
        {
            _config.Backend = null;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "Verify the screenshots from the following perspectives: device-name input field and save/cancel buttons visible within the dialog, no overlap between elements, save/cancel ordered left→right, text/background contrast")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersInputAndButtons()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CancelButton");
        }
    }
}
