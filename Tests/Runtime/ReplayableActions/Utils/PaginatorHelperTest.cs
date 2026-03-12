// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using TestHelper.Attributes;
using TestHelper.UI;
using TestHelper.UI.Paginators;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.ReplayableActions.Utils
{
    [TestFixture]
    public class PaginatorHelperTest
    {
        private const string ScenePath = "../../../Scenes/ButtonOnScrollView.unity";

        [Test]
        public void Initialize_CreatedPageablePaginatorDictionaryKeys()
        {
            Assert.That(PaginatorHelper.PageablePaginatorDictionary.Keys, Is.EquivalentTo(new Type[]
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
        [LoadScene(ScenePath)]
        public void FindPageableObjectInParent_ExistScrollRect_Found()
        {
            var button = GameObject.Find("Button");
            var actual = PaginatorHelper.FindPageableObjectInParent(button);
            Assert.That(actual.Name, Is.EqualTo("Scroll View"));
        }

        [Test]
        [LoadScene(ScenePath)]
        public void FindPageableObjectInParent_ExistDisabledScrollRect_NotFound()
        {
            GameObject.FindAnyObjectByType<ScrollRect>().enabled = false; // disable

            var button = GameObject.Find("Button");
            var actual = PaginatorHelper.FindPageableObjectInParent(button);
            Assert.That(actual, Is.Null);
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task FindPaginator_ExistScrollRect_Found()
        {
            var finder = new GameObjectFinder();
            var scroller = new ReplayableObject(
                name: "Scroll View",
                path: "/Canvas/Scroll View");
            var actual = await PaginatorHelper.FindPaginator(scroller, finder);
            Assert.That(actual, Is.TypeOf<UguiScrollRectPaginator>());
        }

        [Test]
        [LoadScene(ScenePath)]
        public async Task FindPaginator_ExistNotReachableScrollRect_Found()
        {
            var canvas = GameObject.Find("Canvas");
            var blocker = new GameObject(null, typeof(Image));
            blocker.transform.SetParent(canvas.transform);
            blocker.transform.localPosition = Vector3.zero;
            await UniTask.NextFrame();

            var finder = new GameObjectFinder(0.1);
            var scroller = new ReplayableObject(
                name: "Scroll View",
                path: "/Canvas/Scroll View");
            var actual = await PaginatorHelper.FindPaginator(scroller, finder);
            Assert.That(actual, Is.TypeOf<UguiScrollRectPaginator>());
        }
    }
}
