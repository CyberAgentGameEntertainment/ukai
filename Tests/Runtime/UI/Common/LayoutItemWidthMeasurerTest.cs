// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI.Common
{
    [TestFixture]
    public class LayoutItemWidthMeasurerTest
    {
        [Test]
        [CreateScene]
        public void MeasureWidth_ItemWithAPreferredWidth_ReturnsThePreferredWidth()
        {
            var item = (RectTransform)new GameObject("Item", typeof(RectTransform)).transform;
            item.sizeDelta = new Vector2(50f, 22f);
            var layoutElement = item.gameObject.AddComponent<LayoutElement>();
            layoutElement.preferredWidth = 123f;
            var sut = new LayoutItemWidthMeasurer();

            var actual = sut.MeasureWidth(item);

            Assert.That(actual, Is.EqualTo(123f));
        }

        [Test]
        [CreateScene]
        public void MeasureWidth_ItemWithoutAPreferredWidth_ReturnsTheItemsRectWidth()
        {
            var item = (RectTransform)new GameObject("Item", typeof(RectTransform)).transform;
            item.sizeDelta = new Vector2(77f, 22f);
            var sut = new LayoutItemWidthMeasurer();

            var actual = sut.MeasureWidth(item);

            Assert.That(actual, Is.EqualTo(item.rect.width));
        }
    }
}
