// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.UI;
using TestHelper.UI.Paginators;
using Ukai.ReplayableActions.Objects;
using Ukai.TestDoubles;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.Extensions
{
    [TestFixture]
    public class PaginatorPoolExtensionsTest
    {
        private const string ScenePath = "../../Scenes/ButtonOnScrollView.unity";
        private const string ScrollViewPath = "/Canvas/Scroll View";
        private const string MissingScriptScenePath = "../../Scenes/ButtonOnScrollViewWithMissingScript.unity";
        private const string ContentPath = "/Canvas/Scroll View/Viewport/Content";

        private static readonly GameObjectFinder s_finder = new();

        private static PaginatorPool CreateSystemUnderTest() => Config.CreateDefaultPaginatorPool();

        private static async Task<GameObject> FindAsync(string path)
        {
            var result = await s_finder.FindByPathAsync(path, reachable: false);
            return result.GameObject;
        }

        // --- TryGetPageableComponent ---

        [Test]
        [CreateScene]
        public void TryGetPageableComponent_EnabledScrollRect_ReturnsTrueWithScrollRect()
        {
            var scrollRect = new GameObject().AddComponent<ScrollRect>();

            var actual = CreateSystemUnderTest().TryGetPageableComponent(scrollRect.gameObject, out var component);

            Assert.That(actual, Is.True);
            Assert.That(component, Is.SameAs(scrollRect));
        }

        [Test]
        [CreateScene]
        public void TryGetPageableComponent_DisabledScrollRect_ReturnsFalse()
        {
            var scrollRect = new GameObject().AddComponent<ScrollRect>();
            scrollRect.enabled = false;

            var actual = CreateSystemUnderTest().TryGetPageableComponent(scrollRect.gameObject, out _);

            Assert.That(actual, Is.False);
        }

        [Test]
        [CreateScene]
        public void TryGetPageableComponent_NoPageableComponent_ReturnsFalse()
        {
            var gameObject = new GameObject(null, typeof(Image));

            var actual = CreateSystemUnderTest().TryGetPageableComponent(gameObject, out _);

            Assert.That(actual, Is.False);
        }

        [Test]
        [CreateScene]
        public void TryGetPageableComponent_UnregisteredScrollRectSubclass_ReturnsFalse()
        {
            var gameObject = new GameObject(null, typeof(DerivedScrollRect));

            var actual = CreateSystemUnderTest().TryGetPageableComponent(gameObject, out _);

            Assert.That(actual, Is.False);
        }

        [Test]
        [LoadScene(MissingScriptScenePath)]
        public async Task TryGetPageableComponent_MissingScriptWithoutPageableComponent_ReturnsFalse()
        {
            var content = await FindAsync(ContentPath);

            var actual = CreateSystemUnderTest().TryGetPageableComponent(content, out _);

            Assert.That(actual, Is.False);
        }

        [Test]
        [LoadScene(MissingScriptScenePath)]
        public async Task TryGetPageableComponent_MissingScriptWithEnabledScrollRect_ReturnsTrueWithScrollRect()
        {
            var scrollView = await FindAsync(ScrollViewPath);

            var actual = CreateSystemUnderTest().TryGetPageableComponent(scrollView, out var component);

            Assert.That(actual, Is.True);
            Assert.That(component, Is.SameAs(scrollView.GetComponent<ScrollRect>()));
        }

        // --- FindPageableObjectInParent ---

        [Test]
        [LoadScene(ScenePath)]
        public async Task FindPageableObjectInParent_ButtonInsideScrollRect_ReturnsScrollViewObject()
        {
            var button = (await s_finder.FindByNameAsync("Button", reachable: false)).GameObject;

            var actual = CreateSystemUnderTest().FindPageableObjectInParent(button);

            Assert.That(actual, Is.Not.Null);
            Assert.That(actual!.Name, Is.EqualTo("Scroll View"));
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task FindPageableObjectInParent_TargetItselfIsPageable_ReturnsTarget()
        {
            var scrollView = await FindAsync(ScrollViewPath);

            var actual = CreateSystemUnderTest().FindPageableObjectInParent(scrollView);

            Assert.That(actual, Is.Not.Null);
            Assert.That(actual!.Name, Is.EqualTo(scrollView.name));
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task FindPageableObjectInParent_NestedPageableAncestors_ReturnsNearest()
        {
            var handle = await FindAsync($"{ScrollViewPath}/Scrollbar Vertical/Sliding Area/Handle");

            var actual = CreateSystemUnderTest().FindPageableObjectInParent(handle);

            Assert.That(actual, Is.Not.Null);
            Assert.That(actual!.Name, Is.EqualTo("Scrollbar Vertical"));
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task FindPageableObjectInParent_ScrollRectDisabled_ReturnsNull()
        {
            var scrollView = await FindAsync(ScrollViewPath);
            scrollView.GetComponent<ScrollRect>().enabled = false;
            var button = (await s_finder.FindByNameAsync("Button", reachable: false)).GameObject;

            var actual = CreateSystemUnderTest().FindPageableObjectInParent(button);

            Assert.That(actual, Is.Null);
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task FindPageableObjectInParent_PageableAncestorInactive_ReturnsNull()
        {
            var button = (await s_finder.FindByNameAsync("Button", reachable: false)).GameObject;
            var scrollView = await FindAsync(ScrollViewPath);
            scrollView.SetActive(false);

            var actual = CreateSystemUnderTest().FindPageableObjectInParent(button);

            Assert.That(actual, Is.Null);
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task FindPageableObjectInParent_NoPageableAncestor_ReturnsNull()
        {
            var canvas = await FindAsync("/Canvas");

            var actual = CreateSystemUnderTest().FindPageableObjectInParent(canvas);

            Assert.That(actual, Is.Null);
        }

        [Test]
        [Category("Acceptance")]
        [LoadScene(MissingScriptScenePath)]
        public async Task FindPageableObjectInParent_AncestorHasMissingScript_ReturnsScrollViewObject()
        {
            var button = (await s_finder.FindByNameAsync("Button", reachable: false)).GameObject;

            var actual = CreateSystemUnderTest().FindPageableObjectInParent(button);

            Assert.That(actual, Is.Not.Null);
            Assert.That(actual!.Name, Is.EqualTo("Scroll View"));
        }

        // --- RentPaginatorAsync ---

        [Test]
        public async Task RentPaginatorAsync_PageableObjectIsNull_ReturnsNull()
        {
            var actual = await CreateSystemUnderTest().RentPaginatorAsync(null, s_finder);

            Assert.That(actual, Is.Null);
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task RentPaginatorAsync_ScrollRectFound_ReturnsScrollRectPaginatorTargetingIt()
        {
            var scrollRect = (await FindAsync(ScrollViewPath)).GetComponent<ScrollRect>();
            var pageableObject = new ReplayableObject(name: "Scroll View", path: ScrollViewPath);

            var actual = await CreateSystemUnderTest().RentPaginatorAsync(pageableObject, s_finder);

            Assert.That(actual, Is.TypeOf<UguiScrollRectPaginator>());
            // UguiScrollRectPaginator.TargetComponent has no getter, so read its backing field.
            var targetField = typeof(UguiScrollRectPaginator)
                .GetField("_scrollRect", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(targetField!.GetValue(actual), Is.SameAs(scrollRect));
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task RentPaginatorAsync_ScrollRectNotReachable_ReturnsScrollRectPaginator()
        {
            var canvas = await FindAsync("/Canvas");
            var blocker = new GameObject(null, typeof(Image));
            blocker.transform.SetParent(canvas.transform);
            blocker.transform.localPosition = Vector3.zero;
            await UniTask.NextFrame();
            var pageableObject = new ReplayableObject(name: "Scroll View", path: ScrollViewPath);

            var actual = await CreateSystemUnderTest().RentPaginatorAsync(pageableObject, new GameObjectFinder(0.1));

            Assert.That(actual, Is.TypeOf<UguiScrollRectPaginator>());
        }

        [Test]
        [LoadScene(MissingScriptScenePath)]
        public async Task RentPaginatorAsync_ScrollViewHasMissingScript_ReturnsScrollRectPaginator()
        {
            var pageableObject = new ReplayableObject(name: "Scroll View", path: ScrollViewPath);

            var actual = await CreateSystemUnderTest().RentPaginatorAsync(pageableObject, new GameObjectFinder(0.1));

            Assert.That(actual, Is.TypeOf<UguiScrollRectPaginator>());
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task RentPaginatorAsync_ScrollRectDisabled_ReturnsNull()
        {
            (await FindAsync(ScrollViewPath)).GetComponent<ScrollRect>().enabled = false;
            var pageableObject = new ReplayableObject(name: "Scroll View", path: ScrollViewPath);

            var actual = await CreateSystemUnderTest().RentPaginatorAsync(pageableObject, s_finder);

            Assert.That(actual, Is.Null);
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task RentPaginatorAsync_FoundObjectHasNoRentableComponent_ReturnsNull()
        {
            var pageableObject = new ReplayableObject(name: "Canvas", path: "/Canvas");

            var actual = await CreateSystemUnderTest().RentPaginatorAsync(pageableObject, s_finder);

            Assert.That(actual, Is.Null);
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task RentPaginatorAsync_PageableObjectNotFound_ThrowsTimeoutException()
        {
            var pageableObject = new ReplayableObject(name: "Not Exist", path: "/Canvas/Not Exist");

            try
            {
                await CreateSystemUnderTest().RentPaginatorAsync(pageableObject, new GameObjectFinder(0.1));
                Assert.Fail("TimeoutException was not thrown");
            }
            catch (TimeoutException)
            {
                // expected
            }
        }
    }
}
