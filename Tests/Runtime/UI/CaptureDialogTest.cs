// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/IntegrationGuide/Integration_ja.md

#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;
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
using UnityEngine.UI;
using Is = TestHelper.Constraints.Is;

namespace Ukai.UI
{
    [TestFixture]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP006:Implement IDisposable")]
    public class CaptureDialogTest
    {
        private const string HideCapturingWindowInScreenshotLabel = "Hide Capturing Window in Screenshot";

        private static readonly GameObjectFinder s_finder = new(0.1D);
        private Config _config;
        private CaptureDialog? _sut;

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            CaptureDialog.ClearPlayerPrefs();
            _config = new Config();
            _sut?.Dispose();
            _sut = new CaptureDialog(_config);
        }

        [TearDown]
        public void TearDown()
        {
            _sut?.Dispose();
            CaptureDialog.ClearPlayerPrefs();
            UkaiCanvas.DisposeInstance();
        }

        private static async UniTask Click(string name)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);
        }

        private static async UniTask TextInput(string name, string value)
        {
            var matcher = new ComponentMatcher(componentType: typeof(InputField), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var inputOperator = new UguiTextInputOperator();
            await inputOperator.OperateAsync(finderResult.GameObject, value, CancellationToken.None);
        }

        private static async UniTask<Toggle> FindHideCapturingWindowInScreenshotToggleAsync()
        {
            var matcher = new ToggleMatcher(text: HideCapturingWindowInScreenshotLabel);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            return finderResult.GameObject.GetComponent<Toggle>();
        }

        private static async UniTask ClickHideCapturingWindowInScreenshotToggle()
        {
            var toggle = await FindHideCapturingWindowInScreenshotToggleAsync();
            await new UguiClickOperator().OperateAsync(toggle.gameObject);
        }

        private static async UniTask SetHideCapturingWindowInScreenshotToggle(bool isOn)
        {
            var toggle = await FindHideCapturingWindowInScreenshotToggleAsync();
            await new UguiToggleOperator().OperateAsync(toggle.gameObject, isOn);
        }

        private async UniTask<Config> ReplaceSutAsync(bool hideCapturingWindowInScreenshot = false)
        {
            _config = new Config { HideCapturingWindowInScreenshot = hideCapturingWindowInScreenshot };
            _sut?.Dispose();
            // Dispose destroys the dialog at the end of the frame; until then the finder could pick the old
            // dialog's controls, whose buttons are not wired to any ShowDialogAsync.
            await Awaitable.NextFrameAsync();
            _sut = new CaptureDialog(_config);
            return _config;
        }

        private async UniTask<bool> GetToggleIsOnOfNewDialogAsync(bool hideCapturingWindowInScreenshot)
        {
            await ReplaceSutAsync(hideCapturingWindowInScreenshot);
            _sut!.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var toggle = await FindHideCapturingWindowInScreenshotToggleAsync();
            return toggle.isOn;
        }

        private async UniTask SaveToggleValueByStartAsync(bool isOn)
        {
            await ReplaceSutAsync();
            var resultTask = _sut!.ShowDialogAsync();
            await SetHideCapturingWindowInScreenshotToggle(isOn);
            await Click("StartButton");
            await resultTask;
        }

        private static int? GetIntFromPlayerPrefs(string key)
        {
            if (PlayerPrefs.HasKey(key))
            {
                return PlayerPrefs.GetInt(key, int.MinValue);
            }

            return null;
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickStartButton_ReturnsStart()
        {
            var resultTask = _sut!.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("StartButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(CaptureDialogResult.Start));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCloseButton_ReturnsClose()
        {
            var resultTask = _sut!.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("CloseButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(CaptureDialogResult.Close));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickStartButton_SavesScreenshotScaleAsInt()
        {
            var resultTask = _sut!.ShowDialogAsync();
            await TextInput("ScreenshotScale", "50");
            await Click("StartButton");
            await resultTask;

            var savedValue = GetIntFromPlayerPrefs("ukai.ui.capturedialog.screenshot-scale-percent");
            Assert.That(savedValue, Is.EqualTo(50));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_CancellationRequested_TaskCanceled()
        {
            using var cts = new CancellationTokenSource();
            var showTask = _sut!.ShowDialogAsync(cts.Token);
            await Awaitable.NextFrameAsync(cts.Token);

            cts.Cancel();

            try
            {
                await showTask;
                Assert.Fail("Expected OperationCanceledException to be thrown");
            }
            catch (OperationCanceledException)
            {
                // expected
            }
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCloseButton_NotSaveToPlayerPrefs()
        {
            _sut!.ShowDialogAsync().Forget();
            await TextInput("ScreenshotScale", "1");
            await Click("CloseButton");

            Assert.That(GetIntFromPlayerPrefs("ukai.ui.capturedialog.screenshot-scale-percent"), Is.Null);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_NotInputScreenshotScale_SetDefaultValue()
        {
            _sut!.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();
            await Click("StartButton");

            Assert.That(_config.ScreenshotScalePercent, Is.EqualTo(100));
            Assert.That(GetIntFromPlayerPrefs("ukai.ui.capturedialog.screenshot-scale-percent"), Is.EqualTo(100));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_SetDefaultToConfig_UseSetValue()
        {
            _config = new Config { ScreenshotScalePercent = 23 };
            _sut?.Dispose();
            _sut = new CaptureDialog(_config);

            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();
            await Click("StartButton");

            Assert.That(_config.ScreenshotScalePercent, Is.EqualTo(23));
            Assert.That(GetIntFromPlayerPrefs("ukai.ui.capturedialog.screenshot-scale-percent"), Is.EqualTo(23));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_InputScreenshotScale_SetInputValue()
        {
            _sut!.ShowDialogAsync().Forget();
            await TextInput("ScreenshotScale", "45");
            await Click("StartButton");

            Assert.That(_config.ScreenshotScalePercent, Is.EqualTo(45));
            Assert.That(GetIntFromPlayerPrefs("ukai.ui.capturedialog.screenshot-scale-percent"), Is.EqualTo(45));
        }

        [Test]
        [Category("Acceptance")]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SavedValueIsOn_ToggleIsOn()
        {
            await SaveToggleValueByStartAsync(true);

            var actual = await GetToggleIsOnOfNewDialogAsync(false);

            Assert.That(actual, Is.True);
        }

        [Test]
        [Category("Acceptance")]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SavedValueIsOff_ToggleIsOff()
        {
            await SaveToggleValueByStartAsync(false);

            var actual = await GetToggleIsOnOfNewDialogAsync(true);

            Assert.That(actual, Is.False);
        }

        [Test]
        [Category("Acceptance")]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NoSavedValueAndConfigIsOn_ToggleIsOn()
        {
            var actual = await GetToggleIsOnOfNewDialogAsync(true);

            Assert.That(actual, Is.True);
        }

        [Test]
        [Category("Acceptance")]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NoSavedValueAndConfigIsOff_ToggleIsOff()
        {
            var actual = await GetToggleIsOnOfNewDialogAsync(false);

            Assert.That(actual, Is.False);
        }

        [Test]
        [Category("Acceptance")]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_ToggleLabelIsHideCapturingWindowInScreenshot()
        {
            _sut!.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var actual = await FindHideCapturingWindowInScreenshotToggleAsync();

            Assert.That(actual, Is.Not.Null);
        }

        [Test]
        [Category("Acceptance")]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleIsOnAndStartClicked_ConfigAndSavedValueAreOn()
        {
            var config = await ReplaceSutAsync(false);
            var resultTask = _sut!.ShowDialogAsync();
            await ClickHideCapturingWindowInScreenshotToggle();
            await Click("StartButton");
            await resultTask;

            var actualSaved = await GetToggleIsOnOfNewDialogAsync(false);

            Assert.That(config.HideCapturingWindowInScreenshot, Is.True, "Config");
            Assert.That(actualSaved, Is.True, "toggle of a new dialog");
        }

        [Test]
        [Category("Acceptance")]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleIsOffAndStartClicked_ConfigAndSavedValueAreOff()
        {
            var config = await ReplaceSutAsync(true);
            var resultTask = _sut!.ShowDialogAsync();
            await ClickHideCapturingWindowInScreenshotToggle();
            await Click("StartButton");
            await resultTask;

            var actualSaved = await GetToggleIsOnOfNewDialogAsync(true);

            Assert.That(config.HideCapturingWindowInScreenshot, Is.False, "Config");
            Assert.That(actualSaved, Is.False, "toggle of a new dialog");
        }

        [Test]
        [Category("Acceptance")]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleSwitchedAndCloseClicked_ConfigAndSavedValueAreUnchanged([Values] bool initial)
        {
            var config = await ReplaceSutAsync(initial);
            var resultTask = _sut!.ShowDialogAsync();
            await ClickHideCapturingWindowInScreenshotToggle();
            await Click("CloseButton");
            await resultTask;

            var actualSaved = await GetToggleIsOnOfNewDialogAsync(initial);

            Assert.That(config.HideCapturingWindowInScreenshot, Is.EqualTo(initial), "Config");
            Assert.That(actualSaved, Is.EqualTo(initial), "toggle of a new dialog");
        }

        [Test]
        [Category("Acceptance")]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SavedValueIsClearedByClearPlayerPrefs_ToggleIsOff()
        {
            await SaveToggleValueByStartAsync(true);

            CaptureDialog.ClearPlayerPrefs();
            var actual = await GetToggleIsOnOfNewDialogAsync(false);

            Assert.That(actual, Is.False);
        }

        [Test]
        [Category("Acceptance")]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CanceledAfterToggleSwitched_ConfigAndSavedValueAreUnchanged([Values] bool initial)
        {
            var config = await ReplaceSutAsync(initial);
            using var cts = new CancellationTokenSource();
            var resultTask = _sut!.ShowDialogAsync(cts.Token);
            await ClickHideCapturingWindowInScreenshotToggle();

            cts.Cancel();
            try
            {
                await resultTask;
            }
            catch (OperationCanceledException)
            {
                // expected
            }

            var actualSaved = await GetToggleIsOnOfNewDialogAsync(initial);

            Assert.That(config.HideCapturingWindowInScreenshot, Is.EqualTo(initial), "Config");
            Assert.That(actualSaved, Is.EqualTo(initial), "toggle of a new dialog");
        }

        [Test]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SavedValueIsOn_InputsOtherThanSavedValueDoNotAffectToggle([Values] bool config)
        {
            await SaveToggleValueByStartAsync(true);

            var actual = await GetToggleIsOnOfNewDialogAsync(config);

            Assert.That(actual, Is.True);
        }

        [Test]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SavedValueIsOff_InputsOtherThanSavedValueDoNotAffectToggle([Values] bool config)
        {
            await SaveToggleValueByStartAsync(false);

            var actual = await GetToggleIsOnOfNewDialogAsync(config);

            Assert.That(actual, Is.False);
        }

        [Test]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleIsOnAndStartClicked_InputsOtherThanToggleValueDoNotAffectConfigAndSavedValue(
            [Values] bool initial)
        {
            var config = await ReplaceSutAsync(initial);
            var resultTask = _sut!.ShowDialogAsync();
            await SetHideCapturingWindowInScreenshotToggle(true);
            await Click("StartButton");
            await resultTask;

            var actualSaved = await GetToggleIsOnOfNewDialogAsync(false);

            Assert.That(config.HideCapturingWindowInScreenshot, Is.True, "Config");
            Assert.That(actualSaved, Is.True, "toggle of a new dialog");
        }

        [Test]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ToggleIsOffAndStartClicked_InputsOtherThanToggleValueDoNotAffectConfigAndSavedValue(
            [Values] bool initial)
        {
            var config = await ReplaceSutAsync(initial);
            var resultTask = _sut!.ShowDialogAsync();
            await SetHideCapturingWindowInScreenshotToggle(false);
            await Click("StartButton");
            await resultTask;

            var actualSaved = await GetToggleIsOnOfNewDialogAsync(true);

            Assert.That(config.HideCapturingWindowInScreenshot, Is.False, "Config");
            Assert.That(actualSaved, Is.False, "toggle of a new dialog");
        }

        [Test]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_LayoutIsCorrect()
        {
            _sut!.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();
            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var background = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var backgroundRt = (RectTransform)background.GameObject.transform;
            var toggle = await FindHideCapturingWindowInScreenshotToggleAsync();
            var label = toggle.GetComponentInChildren<Text>();
            var screenshotScale = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(InputField), "ScreenshotScale"), reachable: false);
            var closeButton = await s_finder.FindByNameAsync("CloseButton", reachable: false);
            var startButton = await s_finder.FindByNameAsync("StartButton", reachable: false);

            Assert.That(toggle.gameObject, Is.WithinContainer(backgroundRt), "toggle in the dialog");
            Assert.That(label.gameObject, Is.WithinContainer(backgroundRt), "toggle label in the dialog");
            Assert.That(
                new[] { toggle.gameObject, screenshotScale.GameObject, closeButton.GameObject, startButton.GameObject },
                Is.Not.Overlapping, "overlap");
            Assert.That(label, Is.Not.TextOverflowing, "text of the toggle label");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: dialog layout within screen bounds; Close and Start buttons visible; no overlap; text/background contrast; the toggle 'Hide Capturing Window in Screenshot' is shown below 'Screenshot Scale Percent'; contrast between the toggle label and its background; the font size and style of the toggle label match those of the 'Screenshot Scale Percent' label; the toggle's on/off is distinguishable by its checkmark; no missing glyphs")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersBaselineLayout()
        {
            _sut!.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();
        }
    }
}
