// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP006:Implement IDisposable")]
    public class CaptureDialogTest
    {
        private static readonly GameObjectFinder s_finder = new(0.1D);
        private CaptureConfig _config;
        private CaptureDialog _sut;

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            CaptureDialog.ClearPlayerPrefs();
            _config = new CaptureConfig();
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

        private static float? GetFloatFromPlayerPrefs(string key)
        {
            if (PlayerPrefs.HasKey(key))
            {
                return PlayerPrefs.GetFloat(key, float.MinValue);
            }

            return null;
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCancelButton_Cancelled()
        {
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();
            await Click("CancelButton");

            Assert.That(_sut.IsCanceled, Is.True);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCancelButton_NotSaveToPlayerPrefs()
        {
            _sut.ShowDialogAsync().Forget();
            await TextInput("ScreenshotScale", "1.2");
            await Click("CancelButton");

            Assert.That(GetFloatFromPlayerPrefs(CaptureDialog.PlayerPrefsKeyScreenshotScale), Is.Null);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickStartButton_NotCancelled()
        {
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();
            await Click("StartButton");

            Assert.That(_sut.IsCanceled, Is.False);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_NotInputScreenshotScale_SetDefaultValue()
        {
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();
            await Click("StartButton");

            Assert.That(_config.ScreenshotScalePercent, Is.EqualTo(100));
            Assert.That(GetFloatFromPlayerPrefs(CaptureDialog.PlayerPrefsKeyScreenshotScale), Is.EqualTo(100));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_SetDefaultToConfig_UseSetValue()
        {
            _config = new CaptureConfig { ScreenshotScalePercent = 23 };
            _sut?.Dispose();
            _sut = new CaptureDialog(_config);

            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();
            await Click("StartButton");

            Assert.That(_config.ScreenshotScalePercent, Is.EqualTo(23));
            Assert.That(GetFloatFromPlayerPrefs(CaptureDialog.PlayerPrefsKeyScreenshotScale), Is.EqualTo(23));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_InputScreenshotScale_SetInputValue()
        {
            _sut.ShowDialogAsync().Forget();
            await TextInput("ScreenshotScale", "45");
            await Click("StartButton");

            Assert.That(_config.ScreenshotScalePercent, Is.EqualTo(45));
            Assert.That(GetFloatFromPlayerPrefs(CaptureDialog.PlayerPrefsKeyScreenshotScale), Is.EqualTo(45));
        }
    }
}
