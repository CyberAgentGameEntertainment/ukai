// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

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
    [Category("Integration")]
    [FocusGameView]
    public class ConfirmDialogTest
    {
        private static readonly GameObjectFinder s_finder = new(0.5D);
        private Config _config;
        private ConfirmDialog? _sut;

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            _config = new Config();
            _sut?.Dispose();
            _sut = new ConfirmDialog(_config);
        }

        [TearDown]
        public void TearDown()
        {
            _sut?.Dispose();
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
        public async Task ShowDialogAsync_ClickConfirm_ReturnsTrue()
        {
            var resultTask = _sut!.ShowDialogAsync("Are you sure?");
            await Awaitable.NextFrameAsync();

            await Click("ConfirmButton");
            var result = await resultTask;

            Assert.That(result, Is.True);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickDismiss_ReturnsFalse()
        {
            var resultTask = _sut!.ShowDialogAsync("Are you sure?");
            await Awaitable.NextFrameAsync();

            await Click("DismissButton");
            var result = await resultTask;

            Assert.That(result, Is.False);
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: bottom buttons ordered left→right Dismiss, Confirm; no overlap; text/background contrast; full-screen dark scrim")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersDismissThenConfirmButtons()
        {
            _sut!.ShowDialogAsync("Are you sure?").Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();
        }
    }
}
