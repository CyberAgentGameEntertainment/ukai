// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.UI;
using TestHelper.UI.Operators;
using UnityEngine;

namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    public class CapturingWindowTest
    {
        private const int CanvasSortingOrder = 10000;
        private CapturingWindow _sut;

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
        [GameViewResolution(GameViewResolution.VGA)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_NoPlayerPrefs_WindowAppearsDefaultPosition()
        {
            PlayerPrefs.DeleteKey(CapturingWindow.PlayerPrefsKeyX);
            PlayerPrefs.DeleteKey(CapturingWindow.PlayerPrefsKeyY);
            PlayerPrefs.Save();

            using var sut = new CapturingWindow(null, CanvasSortingOrder);

            var finder = new GameObjectFinder();
            var finderResult = await finder.FindByNameAsync("CapturingWindow(Clone)");
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var rectTransform = finderResult.GameObject.GetComponent<RectTransform>();
            Assert.That(rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 202.5f)));
        }

        [TestCase(-1f, 240f)]
        [TestCase(640f, 240f)]
        [TestCase(320f, -1f)]
        [TestCase(320f, 480)]
        [GameViewResolution(GameViewResolution.VGA)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_OutOfScreenPositionInPlayerPrefs_WindowAppearsDefaultPosition(float x, float y)
        {
            PlayerPrefs.SetFloat(CapturingWindow.PlayerPrefsKeyX, x);
            PlayerPrefs.SetFloat(CapturingWindow.PlayerPrefsKeyY, y);
            PlayerPrefs.Save();

            using var sut = new CapturingWindow(null, CanvasSortingOrder);

            var finder = new GameObjectFinder();
            var finderResult = await finder.FindByNameAsync("CapturingWindow(Clone)");
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var rectTransform = finderResult.GameObject.GetComponent<RectTransform>();
            Assert.That(rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 202.5f)));
        }

        [Test]
        [GameViewResolution(GameViewResolution.VGA)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_PlayerPrefs_WindowAppearsPlayerPrefsPosition()
        {
            PlayerPrefs.SetFloat(CapturingWindow.PlayerPrefsKeyX, 23f);
            PlayerPrefs.SetFloat(CapturingWindow.PlayerPrefsKeyY, 57f);
            PlayerPrefs.Save();

            using var sut = new CapturingWindow(null, CanvasSortingOrder);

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
