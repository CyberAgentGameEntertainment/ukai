// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using TestHelper.Attributes;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Paginators;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.ReplayableActions.Utils
{
    [TestFixture]
    public class PaginatorHelperTest
    {
        private static readonly GameObjectFinder s_finder = new();
        private const string ScenePath = "../../../Scenes/ButtonOnScrollView.unity";

        [Test]
        public void Initialize_CreatedPageablePaginatorDictionaryKeys()
        {
            Assert.That(PaginatorHelper.PageablePaginatorDictionary.Keys, Is.EquivalentTo(new[]
                {
                    typeof(ScrollRect),
                    typeof(Scrollbar),
                }
            ));
        }

        [Test]
        public void Initialize_CreatedPageablePaginatorDictionary_ScrollRectPaginator()
        {
            Assert.That(PaginatorHelper.PageablePaginatorDictionary[typeof(ScrollRect)],
                Is.EqualTo(typeof(UguiScrollRectPaginator)));
        }

        [Test]
        public void Initialize_CreatedPageablePaginatorDictionary_ScrollbarPaginator()
        {
            Assert.That(PaginatorHelper.PageablePaginatorDictionary[typeof(Scrollbar)],
                Is.EqualTo(typeof(UguiScrollbarPaginator)));
        }

        [Test]
        [Category("Integration")]
        [LoadScene(ScenePath)]
        public async Task FindPageableObjectInParent_ExistScrollRect_Found()
        {
            var buttonResult = await s_finder.FindByNameAsync("Button", reachable: false);
            var button = buttonResult.GameObject;
            var actual = PaginatorHelper.FindPageableObjectInParent(button);
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual!.Name, Is.EqualTo("Scroll View"));
        }

        [Test]
        [Category("Integration")]
        [LoadScene(ScenePath)]
        public async Task FindPageableObjectInParent_ExistDisabledScrollRect_NotFound()
        {
            var scrollerResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(ScrollRect)), reachable: false);
            scrollerResult.GameObject.GetComponent<ScrollRect>().enabled = false; // disable

            var buttonResult = await s_finder.FindByNameAsync("Button", reachable: false);
            var button = buttonResult.GameObject;
            var actual = PaginatorHelper.FindPageableObjectInParent(button);
            Assert.That(actual, Is.Null);
        }

        [Test]
        [Category("Integration")]
        [LoadScene(ScenePath)]
        public async Task FindPaginator_ExistScrollRect_Found()
        {
            var finder = new GameObjectFinder();
            var scroller = new ReplayableObject(
                name: "Scroll View",
                path: "/Canvas/Scroll View");
            var actual = await PaginatorHelper.FindPaginatorAsync(scroller, finder);
            Assert.That(actual, Is.TypeOf<UguiScrollRectPaginator>());
        }

        [Test]
        [Category("Integration")]
        [LoadScene(ScenePath)]
        public async Task FindPaginator_ExistNotReachableScrollRect_Found()
        {
            var canvasResult = await s_finder.FindByNameAsync("Canvas", reachable: false);
            var canvas = canvasResult.GameObject;
            var blocker = new GameObject(null, typeof(Image));
            blocker.transform.SetParent(canvas.transform);
            blocker.transform.localPosition = Vector3.zero;
            await UniTask.NextFrame();

            var finder = new GameObjectFinder(0.1);
            var scroller = new ReplayableObject(
                name: "Scroll View",
                path: "/Canvas/Scroll View");
            var actual = await PaginatorHelper.FindPaginatorAsync(scroller, finder);
            Assert.That(actual, Is.TypeOf<UguiScrollRectPaginator>());
        }
    }
}
