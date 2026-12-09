// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

// Test-basis: docs/design/Design/EasyCapture_ja.md

using System;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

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
            Assert.That(canvasScaler.referenceResolution, Is.EqualTo(new Vector2(1366, 768)));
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

#if UNITY_6000_4_OR_NEWER
            var eventSystems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude);
#else
            var eventSystems = Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
#endif
            Assert.That(eventSystems, Has.Length.EqualTo(1));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public void GetInstance_EventSystemAlreadyInTheScene_KeepsTheExistingEventSystem()
        {
            var existing = new GameObject("ExistingEventSystem").AddComponent<EventSystem>();

            UkaiCanvas.GetInstance(0);

#if UNITY_6000_4_OR_NEWER
            var eventSystems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude);
#else
            var eventSystems = Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
#endif
            Assert.That(eventSystems, Has.Length.EqualTo(1));
            Assert.That(eventSystems[0], Is.SameAs(existing));
        }

        private static GameObject CreateAliveGameObject() => new();

        private static GameObject CreateDestroyedGameObject()
        {
            var gameObject = new GameObject();
            Object.DestroyImmediate(gameObject);
            return gameObject;
        }

        private static TestCaseData[] s_aliveOrDestroyedGameObjects =
        {
            new TestCaseData(new Func<GameObject>(CreateAliveGameObject)).SetName("{m}(Alive)"),
            new TestCaseData(new Func<GameObject>(CreateDestroyedGameObject)).SetName("{m}(Destroyed)"),
        };

        [Test]
        [CreateScene(unloadOthers: true)]
        public void Contains_NoInstance_ReturnsFalse()
        {
            var gameObject = new GameObject();

            var actual = UkaiCanvas.Contains(gameObject);

            Assert.That(actual, Is.False);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public void Contains_CanvasRootIsDestroyed_ReturnsFalse()
        {
            Object.DestroyImmediate(UkaiCanvas.GetInstance(0).CanvasRoot);
            var gameObject = new GameObject();

            var actual = UkaiCanvas.Contains(gameObject);

            Assert.That(actual, Is.False);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public void Contains_GameObjectIsDestroyed_ReturnsFalse()
        {
            UkaiCanvas.GetInstance(0);
            var gameObject = CreateDestroyedGameObject();

            var actual = UkaiCanvas.Contains(gameObject);

            Assert.That(actual, Is.False);
        }

        private static GameObject CanvasRootItself(GameObject canvasRoot) => canvasRoot;

        private static GameObject CreateGrandchildOf(GameObject canvasRoot)
        {
            var child = new GameObject();
            child.transform.SetParent(canvasRoot.transform);
            var grandchild = new GameObject();
            grandchild.transform.SetParent(child.transform);
            return grandchild;
        }

        private static TestCaseData[] s_canvasRootOrDescendants =
        {
            new TestCaseData(new Func<GameObject, GameObject>(CanvasRootItself)).SetName("{m}(0)"),
            new TestCaseData(new Func<GameObject, GameObject>(CreateGrandchildOf)).SetName("{m}(2)"),
        };

        [TestCaseSource(nameof(s_canvasRootOrDescendants))]
        [CreateScene(unloadOthers: true)]
        public void Contains_GameObjectIsCanvasRootOrItsDescendant_ReturnsTrue(Func<GameObject, GameObject> depth)
        {
            var gameObject = depth(UkaiCanvas.GetInstance(0).CanvasRoot!);

            var actual = UkaiCanvas.Contains(gameObject);

            Assert.That(actual, Is.True);
        }

        private static GameObject CreateParentOf(GameObject canvasRoot)
        {
            var parent = new GameObject();
            canvasRoot.transform.SetParent(parent.transform);
            return parent;
        }

        private static GameObject CreateUnrelated(GameObject canvasRoot) => new();

        private static TestCaseData[] s_gameObjectsNotUnderCanvasRoot =
        {
            new TestCaseData(new Func<GameObject, GameObject>(CreateParentOf)).SetName("{m}(ParentOfCanvasRoot)"),
            new TestCaseData(new Func<GameObject, GameObject>(CreateUnrelated)).SetName("{m}(Unrelated)"),
        };

        [TestCaseSource(nameof(s_gameObjectsNotUnderCanvasRoot))]
        [CreateScene(unloadOthers: true)]
        public void Contains_GameObjectIsNotUnderCanvasRoot_ReturnsFalse(Func<GameObject, GameObject> relation)
        {
            var gameObject = relation(UkaiCanvas.GetInstance(0).CanvasRoot!);

            var actual = UkaiCanvas.Contains(gameObject);

            Assert.That(actual, Is.False);
        }

        [TestCaseSource(nameof(s_aliveOrDestroyedGameObjects))]
        [CreateScene(unloadOthers: true)]
        public void Contains_NoInstance_GameObjectDoesNotAffectReturnValue(Func<GameObject> gameObject)
        {
            var actual = UkaiCanvas.Contains(gameObject());

            Assert.That(actual, Is.False);
        }

        [TestCaseSource(nameof(s_aliveOrDestroyedGameObjects))]
        [CreateScene(unloadOthers: true)]
        public void Contains_CanvasRootIsDestroyed_GameObjectDoesNotAffectReturnValue(Func<GameObject> gameObject)
        {
            Object.DestroyImmediate(UkaiCanvas.GetInstance(0).CanvasRoot);

            var actual = UkaiCanvas.Contains(gameObject());

            Assert.That(actual, Is.False);
        }

        private static GameObject CreateDestroyedFormerDescendantOf(GameObject canvasRoot)
        {
            var child = new GameObject();
            child.transform.SetParent(canvasRoot.transform);
            Object.DestroyImmediate(child);
            return child;
        }

        private static GameObject CreateDestroyedUnrelated(GameObject canvasRoot) => CreateDestroyedGameObject();

        private static TestCaseData[] s_destroyedGameObjects =
        {
            new TestCaseData(new Func<GameObject, GameObject>(CreateDestroyedFormerDescendantOf))
                .SetName("{m}(FormerDescendantOfCanvasRoot)"),
            new TestCaseData(new Func<GameObject, GameObject>(CreateDestroyedUnrelated)).SetName("{m}(Unrelated)"),
        };

        [TestCaseSource(nameof(s_destroyedGameObjects))]
        [CreateScene(unloadOthers: true)]
        public void Contains_GameObjectIsDestroyed_RelationToCanvasRootDoesNotAffectReturnValue(
            Func<GameObject, GameObject> relation)
        {
            var gameObject = relation(UkaiCanvas.GetInstance(0).CanvasRoot!);

            var actual = UkaiCanvas.Contains(gameObject);

            Assert.That(actual, Is.False);
        }
    }
}
