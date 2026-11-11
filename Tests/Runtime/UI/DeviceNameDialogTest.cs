// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/Design/Backend_ja.md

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
using Ukai.Backends;
using Ukai.Internals;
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
            _config = new Config
                { DeviceNames = new DeviceNameMapCache() }; // isolate from the process-wide Shared instance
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

        private static async UniTask<InputField> FindDeviceNameInputFieldAsync()
        {
            var inputResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField), "DeviceName"));
            return inputResult.GameObject.GetComponent<InputField>();
        }

        // --- Initial value: device-name map first, SystemInfo.deviceName fallback ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_ThisDeviceIsInTheDeviceNameMap_TheDeviceNameInputShowsTheMappedName()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[]
                {
                    ("other-device", "Other Device"),
                    (SystemInfo.deviceUniqueIdentifier, "Mapped Device Name"),
                },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var inputField = await FindDeviceNameInputFieldAsync();

            Assert.That(inputField.text, Is.EqualTo("Mapped Device Name"));

            // teardown
            await Click("CancelButton");
        }

        private static readonly TestCaseData[] s_thisDevicesNameUnavailableCases =
        {
            new TestCaseData(new SpyBackend
                    { DeviceNameMapResult = new[] { ("other-device", "Other Device") } })
                .SetName("Shown_ThisDevicesNameIsNotAvailable_TheDeviceNameInputShowsTheSystemDeviceName" +
                         "(not in the map)"),
            new TestCaseData((IBackend?)null)
                .SetName("Shown_ThisDevicesNameIsNotAvailable_TheDeviceNameInputShowsTheSystemDeviceName" +
                         "(no backend)"),
            new TestCaseData(new SpyBackend
                    { FetchDeviceNameMapAsyncException = new BackendException("fetch failed") })
                .SetName("Shown_ThisDevicesNameIsNotAvailable_TheDeviceNameInputShowsTheSystemDeviceName" +
                         "(failing fetch)"),
        };

        [TestCaseSource(nameof(s_thisDevicesNameUnavailableCases))]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_ThisDevicesNameIsNotAvailable_TheDeviceNameInputShowsTheSystemDeviceName(
            IBackend? backend)
        {
            _config.Backend = backend;
            // SpyLogger keeps the failing-fetch case's cache log out of Unity's log handler, which
            // would otherwise fail this test as an unexpected exception log.
            _config.DeviceNames = new DeviceNameMapCache(new SpyLogger());
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var inputField = await FindDeviceNameInputFieldAsync();

            Assert.That(inputField.text, Is.EqualTo(SystemInfo.deviceName));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownWhileTheDeviceNameMapFetchIsInProgress_TheButtonsAreNotInteractable()
        {
            var spyBackend = new SpyBackend { FetchDeviceNameMapGate = new UniTaskCompletionSource() };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var saveResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), reachable: false);
            var cancelResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CancelButton"), reachable: false);

            Assert.That(saveResult.GameObject.GetComponent<Button>().interactable, Is.False, "SaveButton");
            Assert.That(cancelResult.GameObject.GetComponent<Button>().interactable, Is.False, "CancelButton");

            // teardown
            spyBackend.FetchDeviceNameMapGate!.TrySetResult();
            await Awaitable.NextFrameAsync();
            await Click("CancelButton");
        }

        // --- Save ---

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSave_CallsRegisterDeviceNameAsyncWithTheEnteredName()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("DeviceName", "Entered Device Name");
            await Click("SaveButton");
            await resultTask;

            Assert.That(spyBackend.WasRegisterDeviceNameAsyncCalled, Is.True, "register called");
            Assert.That(spyBackend.RegisteredDeviceName, Is.EqualTo("Entered Device Name"), "registered name");
            // The registered name must land in the shared device-name cache (not PlayerPrefs) so
            // later showings and the list views see it without another round trip.
            var map = await _config.DeviceNames.GetAsync(null);
            Assert.That(DeviceNameMapCache.FindName(map, SystemInfo.deviceUniqueIdentifier),
                Is.EqualTo("Entered Device Name"), "device-name cache");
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
        public async Task ShownAgainAfterSaving_TheDeviceNameInputShowsTheJustSavedName()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { (SystemInfo.deviceUniqueIdentifier, "Old Device Name") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("DeviceName", "Renamed Device Name");
            await Click("SaveButton");
            await resultTask;

            _sut.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var inputField = await FindDeviceNameInputFieldAsync();

            Assert.That(inputField.text, Is.EqualTo("Renamed Device Name"), "input text");
            // Fetched only once across both showings: the second showing must read the just-saved
            // name from the shared cache, not from a refetch (whose spy result still says
            // "Old Device Name") nor from PlayerPrefs.
            Assert.That(spyBackend.FetchDeviceNameMapAsyncCallCount, Is.EqualTo(1), "map fetch count");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownAgainAfterCancel_TheDeviceNameInputShowsTheMappedName()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { (SystemInfo.deviceUniqueIdentifier, "Mapped Device Name") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("DeviceName", "Ignored Name");
            await Click("CancelButton");
            await resultTask;

            _sut.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var inputField = await FindDeviceNameInputFieldAsync();

            Assert.That(inputField.text, Is.EqualTo("Mapped Device Name"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownAgainAfterAFailedRegistration_TheDeviceNameInputShowsTheMappedName()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { (SystemInfo.deviceUniqueIdentifier, "Mapped Device Name") },
                RegisterDeviceNameAsyncException = new BackendException("register failed"),
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("DeviceName", "Ignored Name");
            LogAssert.Expect(LogType.Exception, new Regex("BackendException: register failed"));
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();
            await Click("OkButton"); // dismiss the error dialog
            await Click("CancelButton");
            await resultTask;

            _sut.Dispose();
            _sut = new DeviceNameDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var inputField = await FindDeviceNameInputFieldAsync();

            Assert.That(inputField.text, Is.EqualTo("Mapped Device Name"));

            // teardown
            await Click("CancelButton");
        }

        // --- Cancel ---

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

        // --- Registration failure ---

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RegisterDeviceNameFails_ShowsAnErrorDialog()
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

            // teardown
            await Click("OkButton");
            await Click("CancelButton");
            await resultTask;
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RegisterDeviceNameFails_TheDialogStaysOpenWithTheSaveButtonInteractable()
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
            await Click("OkButton"); // dismiss the error dialog
            await Awaitable.NextFrameAsync();

            Assert.That(resultTask.Status, Is.Not.EqualTo(UniTaskStatus.Succeeded), "the dialog stays open");
            var saveResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SaveButton"), interactable: true);
            Assert.That(saveResult.GameObject, Is.Not.Null, "SaveButton is interactable for a retry");

            // teardown
            await Click("CancelButton");
            await resultTask;
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RegisterDeviceNameFailsThenClickSaveAgainAndSucceeds_ReturnsSave()
        {
            var spyBackend = new SpyBackend
                { RegisterDeviceNameAsyncException = new BackendException("register failed") };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: register failed"));
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();
            await Click("OkButton"); // dismiss the error dialog
            spyBackend.RegisterDeviceNameAsyncException = null;
            await Click("SaveButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(DeviceNameDialogResult.Save));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RegisterDeviceNameFailsThenClickCancel_ReturnsCancel()
        {
            _config.Backend = new SpyBackend
                { RegisterDeviceNameAsyncException = new BackendException("register failed") };
            _sut?.Dispose();
            _sut = new DeviceNameDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: register failed"));
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();
            await Click("OkButton"); // dismiss the error dialog
            await Click("CancelButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(DeviceNameDialogResult.Cancel));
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
            "After running this test, verify the screenshots from the following perspectives: save button rendered in a disabled (grayed-out) state, cancel button rendered in an enabled state, save/cancel ordered left→right, label/background contrast, font size, style, and family consistent across both buttons, no missing glyphs (tofu/blank), no sprite distortion, bleeding, or unintended clipping")]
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
            "After running this test, verify the screenshots from the following perspectives: device-name input field and save/cancel buttons visible within the dialog, no overlap between elements, save/cancel ordered left→right, text/background contrast")]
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
