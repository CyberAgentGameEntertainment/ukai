// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.UI;
using TestHelper.UI.Operators;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    public class CapturingWindowTest
    {
        private const int CanvasSortingOrder = 10000;
        private CapturingWindow? _sut;

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            CapturingWindow.ClearPlayerPrefs();
            _sut?.Dispose();
        }

        [TearDown]
        public void TearDown()
        {
            CapturingWindow.ClearPlayerPrefs();
            UkaiCanvas.DisposeInstance();
        }

        [Test]
        // The window default position is derived from the screen size, which is only controllable
        // via [GameViewResolution] in the Editor. In a player build the window falls out of the
        // actual screen and becomes unreachable. Editor only.
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.VGA)]
        [Category("IgnoreCI")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_NoPlayerPrefs_WindowAppearsDefaultPosition()
        {
            PlayerPrefs.DeleteKey("ukai.ui.captureingwindow.x");
            PlayerPrefs.DeleteKey("ukai.ui.captureingwindow.y");
            PlayerPrefs.Save();

            using var sut = new CapturingWindow(null!, CanvasSortingOrder);

            var finder = new GameObjectFinder();
            var finderResult = await finder.FindByNameAsync("CapturingWindow(Clone)");
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var rectTransform = finderResult.GameObject.GetComponent<RectTransform>();
            Assert.That(rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 324f)));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public void Constructor_ProgressMessageIsCaptureModeMessage()
        {
            using var sut = new CapturingWindow(null!, CanvasSortingOrder);

            Assert.That(sut.ProgressMessage, Is.EqualTo("<b>Capture mode:</b>\n"));
        }

        [TestCase(-1f, 240f)]
        [TestCase(1024f, 240f)]
        [TestCase(320f, -1f)]
        [TestCase(320f, 768f)]
        // Falls back to the screen-derived default position, which is only controllable via
        // [GameViewResolution] in the Editor. In a player build the window becomes unreachable. Editor only.
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.VGA)]
        [Category("IgnoreCI")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_OutOfScreenPositionInPlayerPrefs_WindowAppearsDefaultPosition(float x, float y)
        {
            PlayerPrefs.SetFloat("ukai.ui.captureingwindow.x", x);
            PlayerPrefs.SetFloat("ukai.ui.captureingwindow.y", y);
            PlayerPrefs.Save();

            using var sut = new CapturingWindow(null!, CanvasSortingOrder);

            var finder = new GameObjectFinder();
            var finderResult = await finder.FindByNameAsync("CapturingWindow(Clone)");
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var rectTransform = finderResult.GameObject.GetComponent<RectTransform>();
            Assert.That(rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 324f)));
        }

        [Test]
        [GameViewResolution(GameViewResolution.VGA)]
        [Category("IgnoreCI")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_PlayerPrefs_WindowAppearsPlayerPrefsPosition()
        {
            PlayerPrefs.SetFloat("ukai.ui.captureingwindow.x", 23f);
            PlayerPrefs.SetFloat("ukai.ui.captureingwindow.y", 57f);
            PlayerPrefs.Save();

            using var sut = new CapturingWindow(null!, CanvasSortingOrder);

            var finder = new GameObjectFinder();
            var finderResult = await finder.FindByNameAsync("CapturingWindow(Clone)");
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var rectTransform = finderResult.GameObject.GetComponent<RectTransform>();
            Assert.That(rectTransform.anchoredPosition, Is.EqualTo(new Vector2(23f, 57f)));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_ClickStopButton_OnStopClickCalled()
        {
            var isOnStopClickCalled = false;
            using var sut = new CapturingWindow(() => { isOnStopClickCalled = true; }, CanvasSortingOrder);

            var finder = new GameObjectFinder();
            var finderResult = await finder.FindByNameAsync("StopButton");
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);

            Assert.That(isOnStopClickCalled, Is.True);
        }
    }
}
