// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using NUnit.Framework;
using TestHelper.Attributes;
using Ukai.TestDoubles;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.UI
{
    [TestFixture]
    public class DoubleClickHandlerTest
    {
        private static PointerEventData CreatePointerEventData(int clickCount) =>
            new(null!) { clickCount = clickCount };

        [TestCase(0)]
        [TestCase(1)]
        [CreateScene]
        public void OnPointerClick_ClickCountBelowTwo_DoesNotReportADoubleClick(int clickCount)
        {
            var sut = new GameObject("DoubleClickHandler").AddComponent<DoubleClickHandler>();
            var wasDoubleClicked = false;
            sut.DoubleClicked = () => wasDoubleClicked = true;

            sut.OnPointerClick(CreatePointerEventData(clickCount));

            Assert.That(wasDoubleClicked, Is.False);
        }

        [TestCase(2)]
        [TestCase(3)]
        [CreateScene]
        public void OnPointerClick_ClickCountAtLeastTwo_ReportsADoubleClick(int clickCount)
        {
            var sut = new GameObject("DoubleClickHandler").AddComponent<DoubleClickHandler>();
            var doubleClickedCount = 0;
            sut.DoubleClicked = () => doubleClickedCount++;

            sut.OnPointerClick(CreatePointerEventData(clickCount));

            Assert.That(doubleClickedCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene]
        public void OnPointerDown_DispatchedThroughTheHierarchy_TheAncestorPointerDownHandlerDoesNotReceiveIt()
        {
            var ancestor = new GameObject("Ancestor");
            var spy = ancestor.AddComponent<SpyOnPointerDownHandler>();
            var child = new GameObject("DoubleClickHandler");
            child.transform.SetParent(ancestor.transform);
            child.AddComponent<DoubleClickHandler>();

            ExecuteEvents.ExecuteHierarchy(child, CreatePointerEventData(clickCount: 0),
                ExecuteEvents.pointerDownHandler);

            Assert.That(spy.WasPointerDown, Is.False);
        }
    }
}
