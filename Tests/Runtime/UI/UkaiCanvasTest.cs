// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    public class UkaiCanvasTest
    {
        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
        }

        [TearDown]
        public void TearDown()
        {
            UkaiCanvas.DisposeInstance();
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [Category("IgnoreCI")]
        public async Task GetInstance_FreshInstance_CanvasScaleFactorIsDerivedFromScreenHeight()
        {
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            var screenHeight = Screen.height;
            var canvas = UkaiCanvas.GetInstance(0).CanvasRoot!.GetComponent<Canvas>();

            Assert.That(canvas.scaleFactor, Is.EqualTo(screenHeight / 480f));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [Category("IgnoreCI")]
        public async Task GetInstance_AfterDisposeInstance_CanvasScaleFactorIsDerivedFromScreenHeight()
        {
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            UkaiCanvas.GetInstance(0);
            UkaiCanvas.DisposeInstance();

            var screenHeight = Screen.height;
            var canvas = UkaiCanvas.GetInstance(0).CanvasRoot!.GetComponent<Canvas>();

            Assert.That(canvas.scaleFactor, Is.EqualTo(screenHeight / 480f));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public void GetInstance_FreshInstance_CanvasScalerIsEnabled()
        {
            var canvasScaler = UkaiCanvas.GetInstance(0).CanvasRoot!.GetComponent<CanvasScaler>();

            Assert.That(canvasScaler.enabled, Is.True);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public void GetInstance_FreshInstance_CanvasScalerKeepsTheConfiguredScaleSettings()
        {
            var canvasScaler = UkaiCanvas.GetInstance(0).CanvasRoot!.GetComponent<CanvasScaler>();

            Assert.That(canvasScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(canvasScaler.referenceResolution, Is.EqualTo(new Vector2(800, 480)));
            Assert.That(canvasScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight));
            Assert.That(canvasScaler.matchWidthOrHeight, Is.EqualTo(1f));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public void GetInstance_FreshInstance_CanvasUsesScreenSpaceOverlayRenderMode()
        {
            var canvas = UkaiCanvas.GetInstance(0).CanvasRoot!.GetComponent<Canvas>();

            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
        }

        [TestCase(0)]
        [TestCase(1000)]
        [CreateScene(camera: true, unloadOthers: true)]
        public void GetInstance_FreshInstance_CanvasSortingOrderIsTheGivenValue(int sortingOrder)
        {
            var canvas = UkaiCanvas.GetInstance(sortingOrder).CanvasRoot!.GetComponent<Canvas>();

            Assert.That(canvas.sortingOrder, Is.EqualTo(sortingOrder));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public void GetInstance_FreshInstance_CanvasRootHasAGraphicRaycaster()
        {
            var canvasRoot = UkaiCanvas.GetInstance(0).CanvasRoot!;

            Assert.That(canvasRoot.GetComponent<GraphicRaycaster>(), Is.Not.Null);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public void GetInstance_CalledTwice_ReturnsTheSameInstance()
        {
            var first = UkaiCanvas.GetInstance(0);
            var second = UkaiCanvas.GetInstance(0);

            Assert.That(second, Is.SameAs(first));
            Assert.That(second.CanvasRoot, Is.SameAs(first.CanvasRoot));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public void GetInstance_NoEventSystemInTheScene_CreatesAnEventSystem()
        {
            UkaiCanvas.GetInstance(0);

            var eventSystems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
            Assert.That(eventSystems, Has.Length.EqualTo(1));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public void GetInstance_EventSystemAlreadyInTheScene_KeepsTheExistingEventSystem()
        {
            var existing = new GameObject("ExistingEventSystem").AddComponent<EventSystem>();

            UkaiCanvas.GetInstance(0);

            var eventSystems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
            Assert.That(eventSystems, Has.Length.EqualTo(1));
            Assert.That(eventSystems[0], Is.SameAs(existing));
        }
    }
}
