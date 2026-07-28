// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    public class DialogBodyResizerTest
    {
        private static RectTransform CreateRectTransform(string name, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);
            return rt;
        }

        [Test]
        [CreateScene]
        public void Grow_ZeroHeightDelta_LeavesTheDialogBodyHeightUnchanged()
        {
            var body = CreateRectTransform("DialogBody", 360f, 200f);
            var background = CreateRectTransform("DialogBackground", 360f, 200f);
            var sut = new DialogBodyResizer(body, background);

            sut.Grow(0f);

            Assert.That(body.sizeDelta.y, Is.EqualTo(200f));
        }

        [Test]
        [CreateScene]
        public void Grow_PositiveHeightDelta_IncreasesTheDialogBodyHeightByThatDelta()
        {
            var body = CreateRectTransform("DialogBody", 360f, 200f);
            var background = CreateRectTransform("DialogBackground", 360f, 200f);
            var sut = new DialogBodyResizer(body, background);

            sut.Grow(42f);

            Assert.That(body.sizeDelta.y, Is.EqualTo(242f));
        }

        [Test]
        [CreateScene]
        public void Grow_NegativeHeightDelta_DecreasesTheDialogBodyHeightByThatDelta()
        {
            var body = CreateRectTransform("DialogBody", 360f, 200f);
            var background = CreateRectTransform("DialogBackground", 360f, 200f);
            var sut = new DialogBodyResizer(body, background);

            sut.Grow(-42f);

            Assert.That(body.sizeDelta.y, Is.EqualTo(158f));
        }

        [Test]
        [CreateScene]
        public void Grow_DialogBodyHasAPreferredHeight_IncreasesThatPreferredHeight()
        {
            var body = CreateRectTransform("DialogBody", 360f, 200f);
            var layoutElement = body.gameObject.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 200f;
            var background = CreateRectTransform("DialogBackground", 360f, 200f);
            var sut = new DialogBodyResizer(body, background);

            sut.Grow(50f);

            Assert.That(layoutElement.preferredHeight, Is.EqualTo(250f));
        }

        [Test]
        [CreateScene]
        public void Grow_DialogBodyHasNoPreferredHeight_LeavesThePreferredHeightUnset()
        {
            var body = CreateRectTransform("DialogBody", 360f, 200f);
            var layoutElement = body.gameObject.AddComponent<LayoutElement>();
            Assume.That(layoutElement.preferredHeight, Is.EqualTo(-1f),
                "LayoutElement.preferredHeight default is unset (-1)");
            var background = CreateRectTransform("DialogBackground", 360f, 200f);
            var sut = new DialogBodyResizer(body, background);

            sut.Grow(50f);

            Assert.That(layoutElement.preferredHeight, Is.EqualTo(-1f));
        }

        [Test]
        [CreateScene]
        public void Grow_NonZeroHeightDelta_UpdatesTheDialogBackgroundHeightImmediately()
        {
            var background = new GameObject("DialogBackground", typeof(RectTransform),
                typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            var backgroundRt = (RectTransform)background.transform;
            var layoutGroup = background.GetComponent<VerticalLayoutGroup>();
            layoutGroup.padding = new RectOffset(0, 0, 0, 0);
            layoutGroup.spacing = 0f;
            layoutGroup.childControlHeight = true;
            layoutGroup.childForceExpandHeight = false;
            var fitter = background.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var body = new GameObject("DialogBody", typeof(RectTransform));
            var bodyRt = (RectTransform)body.transform;
            bodyRt.SetParent(backgroundRt, false);
            bodyRt.sizeDelta = new Vector2(360f, 200f);
            var layoutElement = body.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 200f;

            LayoutRebuilder.ForceRebuildLayoutImmediate(backgroundRt);
            var heightBeforeGrow = backgroundRt.rect.height;

            var sut = new DialogBodyResizer(bodyRt, backgroundRt);
            sut.Grow(50f);

            // No frame wait here: the assertion right after Grow() is the point of this test — the
            // background must already reflect the new height synchronously, not on a later layout pass.
            Assert.That(backgroundRt.rect.height, Is.EqualTo(heightBeforeGrow + 50f).Within(0.01f));
        }
    }
}
