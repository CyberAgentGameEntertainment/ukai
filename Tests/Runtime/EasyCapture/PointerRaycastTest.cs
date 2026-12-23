// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

// Test-basis: docs/design/Design/EasyCapture_ja.md
// Test-basis: Library/PackageCache/com.unity.ugui@b95364aab964/Runtime/UGUI/EventSystem/InputModules/PointerInputModule.cs

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using Ukai.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Ukai.EasyCapture
{
    [TestFixture]
    public class PointerRaycastTest
    {
        public enum HitsBehindFirst
        {
            None,
            GameObject,
            UkaiUi,
        }

        public enum Buffer
        {
            Empty,
            HoldsStaleResults,
        }

        private const int BackSortingOrder = 0;
        private const int FrontSortingOrder = 1;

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

        private static Vector2 ScreenCenter => new(Screen.width / 2f, Screen.height / 2f);

        private static EventSystem CreateEventSystem() => new GameObject().AddComponent<EventSystem>();

        private static GameObject CreateGameCanvas(int sortingOrder)
        {
            var gameObject = new GameObject("GameCanvas");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            gameObject.AddComponent<GraphicRaycaster>();
            return gameObject;
        }

        private static GameObject CreateUkaiCanvasRoot(int sortingOrder) =>
            UkaiCanvas.GetInstance(sortingOrder).CanvasRoot!;

        private static GameObject CreateFullScreenImage(GameObject parent, string name)
        {
            var gameObject = new GameObject(name);
            var rectTransform = gameObject.AddComponent<RectTransform>();
            rectTransform.SetParent(parent.transform, false);
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            gameObject.AddComponent<Image>();
            return gameObject;
        }

        private static List<RaycastResult> CreateBuffer(Buffer buffer) => buffer switch
        {
            Buffer.Empty => new List<RaycastResult>(),
            _ => new List<RaycastResult> { new() { gameObject = new GameObject("Stale") } },
        };

        // The arrangement is checked by the test's own raycast, so that a hit that never happens cannot let
        // a test expecting null pass.
        private static async Task AssumeHitsAsync(EventSystem eventSystem, params GameObject[] expectedHits)
        {
            await Awaitable.NextFrameAsync(); // Graphics are not raycastable until their canvas is rendered
            var hits = new List<RaycastResult>();
            eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = ScreenCenter }, hits);
            Assume.That(hits.Select(x => x.gameObject), Is.EqualTo(expectedHits));
        }

        private static GameObject[] ArrangeFirstHitIsNotUkaiUi(HitsBehindFirst hitsBehindFirst)
        {
            var gameCanvas = CreateGameCanvas(FrontSortingOrder);
            var behind = hitsBehindFirst switch
            {
                HitsBehindFirst.GameObject => CreateFullScreenImage(gameCanvas, "GameObjectBehind"),
                HitsBehindFirst.UkaiUi => CreateFullScreenImage(CreateUkaiCanvasRoot(BackSortingOrder), "UkaiUi"),
                _ => null,
            };
            var first = CreateFullScreenImage(gameCanvas, "First"); // The later sibling is in front
            return new[] { first, behind }.OfType<GameObject>().ToArray();
        }

        private static GameObject[] ArrangeFirstHitIsUkaiUi(HitsBehindFirst hitsBehindFirst)
        {
            var ukaiCanvasRoot = CreateUkaiCanvasRoot(FrontSortingOrder);
            var behind = hitsBehindFirst switch
            {
                HitsBehindFirst.GameObject => CreateFullScreenImage(CreateGameCanvas(BackSortingOrder), "GameObject"),
                HitsBehindFirst.UkaiUi => CreateFullScreenImage(ukaiCanvasRoot, "UkaiUiBehind"),
                _ => null,
            };
            var first = CreateFullScreenImage(ukaiCanvasRoot, "First"); // The later sibling is in front
            return new[] { first, behind }.OfType<GameObject>().ToArray();
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RaycastTopmost_NoHit_ReturnsNull()
        {
            var eventSystem = CreateEventSystem();
            await AssumeHitsAsync(eventSystem);

            var actual = PointerRaycast.RaycastTopmost(eventSystem, ScreenCenter, new List<RaycastResult>());

            Assert.That(actual, Is.Null);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RaycastTopmost_FirstHitIsNotUkaiUi_ReturnsFirstHit()
        {
            var eventSystem = CreateEventSystem();
            var expectedHits = ArrangeFirstHitIsNotUkaiUi(HitsBehindFirst.GameObject);
            await AssumeHitsAsync(eventSystem, expectedHits);

            var actual = PointerRaycast.RaycastTopmost(eventSystem, ScreenCenter, new List<RaycastResult>());

            Assert.That(actual, Is.SameAs(expectedHits[0]));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RaycastTopmost_FirstHitIsUkaiUi_ReturnsNull()
        {
            var eventSystem = CreateEventSystem();
            await AssumeHitsAsync(eventSystem, ArrangeFirstHitIsUkaiUi(HitsBehindFirst.None));

            var actual = PointerRaycast.RaycastTopmost(eventSystem, ScreenCenter, new List<RaycastResult>());

            Assert.That(actual, Is.Null);
        }

        [TestCase(10, 0f, 0f, 5f, 8f)]
        [TestCase(10, 0f, 0f, 0f, 0f)]
        [TestCase(10, 0f, 0f, 0f, 9.99f)]
        [CreateScene(unloadOthers: true)]
        public void ExceedsDragThreshold_DistanceIsLessThanThreshold_ReturnsFalse(int pixelDragThreshold,
            float pressX, float pressY, float currentX, float currentY)
        {
            var eventSystem = CreateEventSystem();
            eventSystem.pixelDragThreshold = pixelDragThreshold;

            var actual = PointerRaycast.ExceedsDragThreshold(eventSystem, new Vector2(pressX, pressY),
                new Vector2(currentX, currentY));

            Assert.That(actual, Is.False);
        }

        [TestCase(10, 0f, 0f, 6f, 8f)]
        [TestCase(10, 0f, 0f, 5f, 12f)]
        [TestCase(0, 0f, 0f, 0f, 0f)]
        [CreateScene(unloadOthers: true)]
        public void ExceedsDragThreshold_DistanceIsEqualToOrGreaterThanThreshold_ReturnsTrue(int pixelDragThreshold,
            float pressX, float pressY, float currentX, float currentY)
        {
            var eventSystem = CreateEventSystem();
            eventSystem.pixelDragThreshold = pixelDragThreshold;

            var actual = PointerRaycast.ExceedsDragThreshold(eventSystem, new Vector2(pressX, pressY),
                new Vector2(currentX, currentY));

            Assert.That(actual, Is.True);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RaycastTopmost_NoHit_InputsOtherThanHitsDoNotAffectResult([Values] Buffer buffer)
        {
            var eventSystem = CreateEventSystem();
            await AssumeHitsAsync(eventSystem);

            var actual = PointerRaycast.RaycastTopmost(eventSystem, ScreenCenter, CreateBuffer(buffer));

            Assert.That(actual, Is.Null);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RaycastTopmost_FirstHitIsNotUkaiUi_InputsOtherThanFirstHitDoNotAffectResult(
            [Values] HitsBehindFirst hitsBehindFirst, [Values] Buffer buffer)
        {
            var eventSystem = CreateEventSystem();
            var expectedHits = ArrangeFirstHitIsNotUkaiUi(hitsBehindFirst);
            await AssumeHitsAsync(eventSystem, expectedHits);

            var actual = PointerRaycast.RaycastTopmost(eventSystem, ScreenCenter, CreateBuffer(buffer));

            Assert.That(actual, Is.SameAs(expectedHits[0]));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task RaycastTopmost_FirstHitIsUkaiUi_InputsOtherThanFirstHitDoNotAffectResult(
            [Values] HitsBehindFirst hitsBehindFirst, [Values] Buffer buffer)
        {
            var eventSystem = CreateEventSystem();
            var expectedHits = ArrangeFirstHitIsUkaiUi(hitsBehindFirst);
            await AssumeHitsAsync(eventSystem, expectedHits);

            var actual = PointerRaycast.RaycastTopmost(eventSystem, ScreenCenter, CreateBuffer(buffer));

            Assert.That(actual, Is.Null);
        }

        private static readonly Vector2[] s_pressPositions =
        {
            new(0, 0), new(100, 200), new(-50, -30),
        };

        private static readonly Vector2[] s_displacementsLessThanThreshold =
        {
            new(5, 8), new(-5, 8), new(5, -8), new(-8, -5),
        };

        private static readonly Vector2[] s_displacementsEqualToThreshold =
        {
            new(6, 8), new(-6, 8), new(6, -8), new(-8, -6),
        };

        [Test]
        // Editor only: [ValueSource] gets no arguments on a player built with High managed stripping
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [CreateScene(unloadOthers: true)]
        public void
            ExceedsDragThreshold_DistanceIsLessThanThreshold_InputsOtherThanDistanceAndThresholdDoNotAffectResult(
                [ValueSource(nameof(s_pressPositions))]
                Vector2 pressPosition,
                [ValueSource(nameof(s_displacementsLessThanThreshold))]
                Vector2 displacement)
        {
            var eventSystem = CreateEventSystem();
            eventSystem.pixelDragThreshold = 10;

            var actual = PointerRaycast.ExceedsDragThreshold(eventSystem, pressPosition, pressPosition + displacement);

            Assert.That(actual, Is.False);
        }

        [Test]
        // Editor only: [ValueSource] gets no arguments on a player built with High managed stripping
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [CreateScene(unloadOthers: true)]
        public void
            ExceedsDragThreshold_DistanceIsEqualToOrGreaterThanThreshold_InputsOtherThanDistanceAndThresholdDoNotAffectResult(
                [ValueSource(nameof(s_pressPositions))]
                Vector2 pressPosition,
                [ValueSource(nameof(s_displacementsEqualToThreshold))]
                Vector2 displacement)
        {
            var eventSystem = CreateEventSystem();
            eventSystem.pixelDragThreshold = 10;

            var actual = PointerRaycast.ExceedsDragThreshold(eventSystem, pressPosition, pressPosition + displacement);

            Assert.That(actual, Is.True);
        }
    }
}
