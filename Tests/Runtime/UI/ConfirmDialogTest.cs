// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using UnityEngine;
using UnityEngine.TestTools.Utils;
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
        private ConfirmDialog _sut;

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
            var resultTask = _sut.ShowDialogAsync("Are you sure?");
            await Awaitable.NextFrameAsync();

            await Click("ConfirmButton");
            var result = await resultTask;

            Assert.That(result, Is.True);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickDismiss_ReturnsFalse()
        {
            var resultTask = _sut.ShowDialogAsync("Are you sure?");
            await Awaitable.NextFrameAsync();

            await Click("DismissButton");
            var result = await resultTask;

            Assert.That(result, Is.False);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_BlockerScrimMatchesSharedDarkColor()
        {
            _sut.ShowDialogAsync("Are you sure?").Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var blockerResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "Blocker"), reachable: false);
            var scrimImage = blockerResult.GameObject.GetComponent<Image>();

            var expected = new Color(0f, 0f, 0f, 0.8627f);
            Assert.That(scrimImage.color, Is.EqualTo(expected).Using(new ColorEqualityComparer(0.01f)));

            // teardown
            await Click("DismissButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: bottom buttons ordered left→right Dismiss, Confirm; no overlap; text/background contrast; full-screen dark scrim")]
        [TakeScreenshot]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersDismissThenConfirmButtons()
        {
            _sut.ShowDialogAsync("Are you sure?").Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();
        }
    }
}
