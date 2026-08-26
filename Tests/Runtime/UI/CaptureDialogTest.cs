// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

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

namespace Ukai.UI
{
    [TestFixture]
    [FocusGameView]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP006:Implement IDisposable")]
    public class CaptureDialogTest
    {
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
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: dialog layout within screen bounds; Close and Start buttons visible; no overlap; text/background contrast")]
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
