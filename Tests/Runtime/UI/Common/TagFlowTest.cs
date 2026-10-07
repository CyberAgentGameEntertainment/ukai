// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using Ukai.Internals;
using Ukai.TestDoubles;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI.Common
{
    [TestFixture]
    public class TagFlowTest
    {
        // Round numbers make the packing arithmetic easy to reason about; unrelated to any prefab authoring.
        private static readonly TagFlowMetrics Metrics = new(rowWidth: 100f, itemSpacing: 10f, rowHeight: 20f,
            rowSpacing: 5f);

        private static RectTransform CreateFlowRoot(float initialHeight)
        {
            var go = new GameObject("TagFlow", typeof(RectTransform), typeof(VerticalLayoutGroup));
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(Metrics.RowWidth, initialHeight);
            return rt;
        }

        private static Button[] FindTagButtons(RectTransform flowRoot) =>
            flowRoot.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Tag:")).ToArray();

        private static Button? FindAddButton(RectTransform flowRoot) =>
            flowRoot.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "AddTagButton");

        private static int RowIndexOf(Transform item) =>
            int.Parse(item.parent!.name.Substring("TagRow".Length));

        // --- Render: item creation ---

        private static readonly object?[] NullOrEmptyTagsSource =
        {
            null,
            Array.Empty<string>(),
        };

        [TestCaseSource(nameof(NullOrEmptyTagsSource))]
        [CreateScene]
        public void Render_NullOrEmptyTags_ShowsOnlyTheAddButtonInASingleRow(string[]? tags)
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            using var sut = new TagFlow(flowRoot, Metrics, new StubItemWidthMeasurer());

            sut.Render(tags);

            Assert.That(FindTagButtons(flowRoot), Is.Empty);
            var addButton = FindAddButton(flowRoot);
            Assert.That(addButton, Is.Not.Null);
            Assert.That(RowIndexOf(addButton!.transform), Is.EqualTo(0));
        }

        [Test]
        [CreateScene]
        public void Render_TagList_CreatesOneClickableCellPerTag()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            using var sut = new TagFlow(flowRoot, Metrics, new StubItemWidthMeasurer());

            sut.Render(new[] { "regression", "ios" });

            var tagButtons = FindTagButtons(flowRoot);
            Assert.That(tagButtons, Has.Length.EqualTo(2));
            Assert.That(tagButtons.Select(b => b.GetComponentInChildren<Text>().text),
                Is.EquivalentTo(new[] { "regression", "ios" }));
        }

        [Test]
        [CreateScene]
        public void Render_TagsFitWithinRowWidth_PlacesAllTagsAndTheAddButtonInOneRow()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            var measurer = new StubItemWidthMeasurer { DefaultWidth = 20f };
            using var sut = new TagFlow(flowRoot, Metrics, measurer);

            sut.Render(new[] { "tag-a", "tag-b" });

            var addButton = FindAddButton(flowRoot)!;
            var rows = FindTagButtons(flowRoot).Select(b => RowIndexOf(b.transform))
                .Append(RowIndexOf(addButton.transform));
            Assert.That(rows, Has.All.EqualTo(0));
        }

        [Test]
        [CreateScene]
        public void Render_TagsExceedRowWidth_PlacesTheOverflowingItemsOnAdditionalRows()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            var measurer = new StubItemWidthMeasurer { DefaultWidth = 30f };
            using var sut = new TagFlow(flowRoot, Metrics, measurer);

            // tag-a(30) + tag-b(30): used 30, then 30+10+30=70 <= 100 -> both row0.
            // tag-c(30): 70+10+30=110 > 100 -> row1.
            sut.Render(new[] { "tag-a", "tag-b", "tag-c" });

            var tagButtons = FindTagButtons(flowRoot).ToDictionary(b => b.GetComponentInChildren<Text>().text, b => b);
            Assert.That(RowIndexOf(tagButtons["tag-c"].transform),
                Is.GreaterThan(RowIndexOf(tagButtons["tag-a"].transform)));
        }

        [Test]
        [CreateScene]
        public void Render_Always_PlacesTheAddButtonAfterTheLastTag()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            var measurer = new StubItemWidthMeasurer { DefaultWidth = 30f };
            using var sut = new TagFlow(flowRoot, Metrics, measurer);

            sut.Render(new[] { "tag-a", "tag-b", "tag-c" });

            var addButton = FindAddButton(flowRoot)!;
            var maxTagRowIndex = FindTagButtons(flowRoot).Max(b => RowIndexOf(b.transform));
            Assert.That(RowIndexOf(addButton.transform), Is.EqualTo(maxTagRowIndex),
                "the add button must be on the last row");
            Assert.That(addButton.transform.GetSiblingIndex(),
                Is.EqualTo(addButton.transform.parent!.childCount - 1),
                "the add button must be the last item within its row");
        }

        [Test]
        [CreateScene]
        public void Render_ItemWiderThanRowWidth_ClampsThatItemsWidthToRowWidth()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            var measurer = new StubItemWidthMeasurer();
            measurer.WidthsByName["Tag:wide-tag"] = 500f;
            using var sut = new TagFlow(flowRoot, Metrics, measurer);

            sut.Render(new[] { "wide-tag" });

            var tagButton = FindTagButtons(flowRoot).Single();
            var rect = tagButton.GetComponent<RectTransform>();
            Assert.That(rect.rect.width, Is.EqualTo(Metrics.RowWidth));
        }

        // --- Render: HeightChanged / flow root height ---

        [Test]
        [CreateScene]
        public void Render_FirstRenderKeepsTheAuthoredHeight_DoesNotRaiseHeightChanged()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight); // authored for exactly one row
            var measurer = new StubItemWidthMeasurer { DefaultWidth = 20f };
            using var sut = new TagFlow(flowRoot, Metrics, measurer);
            float? raisedDelta = null;
            sut.HeightChanged = d => raisedDelta = d;

            sut.Render(new[] { "tag-a" }); // fits in one row, matching the authored height

            Assert.That(raisedDelta, Is.Null);
        }

        [Test]
        [CreateScene]
        public void Render_RowCountIncreases_RaisesHeightChangedWithAPositiveDelta()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            var measurer = new StubItemWidthMeasurer { DefaultWidth = 30f };
            using var sut = new TagFlow(flowRoot, Metrics, measurer);
            sut.Render(new[] { "tag-a" }); // one row baseline

            float? raisedDelta = null;
            sut.HeightChanged = d => raisedDelta = d;
            sut.Render(new[] { "tag-a", "tag-b", "tag-c" }); // overflows to a second row

            Assert.That(raisedDelta, Is.Not.Null);
            Assert.That(raisedDelta, Is.GreaterThan(0f));
        }

        [Test]
        [CreateScene]
        public void Render_RowCountDecreases_RaisesHeightChangedWithANegativeDelta()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            var measurer = new StubItemWidthMeasurer { DefaultWidth = 30f };
            using var sut = new TagFlow(flowRoot, Metrics, measurer);
            sut.Render(new[] { "tag-a", "tag-b", "tag-c" }); // two rows baseline

            float? raisedDelta = null;
            sut.HeightChanged = d => raisedDelta = d;
            sut.Render(new[] { "tag-a" }); // back to one row

            Assert.That(raisedDelta, Is.Not.Null);
            Assert.That(raisedDelta, Is.LessThan(0f));
        }

        [Test]
        [CreateScene]
        public void Render_RowCountUnchanged_DoesNotRaiseHeightChanged()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            var measurer = new StubItemWidthMeasurer { DefaultWidth = 20f };
            using var sut = new TagFlow(flowRoot, Metrics, measurer);
            sut.Render(new[] { "tag-a" }); // one row baseline

            float? raisedDelta = null;
            sut.HeightChanged = d => raisedDelta = d;
            sut.Render(new[] { "tag-b" }); // still one row

            Assert.That(raisedDelta, Is.Null);
        }

        [Test]
        [CreateScene]
        public void Render_RowCountChanges_UpdatesTheFlowRootHeight()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            var measurer = new StubItemWidthMeasurer { DefaultWidth = 30f };
            using var sut = new TagFlow(flowRoot, Metrics, measurer);
            sut.Render(new[] { "tag-a" }); // one row baseline

            sut.Render(new[] { "tag-a", "tag-b", "tag-c" }); // overflows to a second row

            var expectedHeight = TagFlowLayout.MeasureHeight(2, Metrics);
            Assert.That(flowRoot.sizeDelta.y, Is.EqualTo(expectedHeight).Within(0.01f));
        }

        [Test]
        [CreateScene]
        public void Render_AfterAPreviousRender_RemovesThePreviousTagCells()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            using var sut = new TagFlow(flowRoot, Metrics, new StubItemWidthMeasurer());
            sut.Render(new[] { "old-tag" });

            sut.Render(new[] { "new-tag" });

            Assert.That(FindTagButtons(flowRoot).Any(b => b.GetComponentInChildren<Text>().text == "old-tag"),
                Is.False);
        }

        // --- Clicks ---

        [Test]
        [CreateScene]
        public void ClickTag_Always_ReportsThatTag()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            using var sut = new TagFlow(flowRoot, Metrics, new StubItemWidthMeasurer());
            sut.Render(new[] { "regression" });
            string? clickedTag = null;
            sut.TagClicked = tag => clickedTag = tag;

            FindTagButtons(flowRoot).Single().onClick.Invoke();

            Assert.That(clickedTag, Is.EqualTo("regression"));
        }

        [Test]
        [CreateScene]
        public void ClickAddButton_Always_ReportsAnAddRequest()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            using var sut = new TagFlow(flowRoot, Metrics, new StubItemWidthMeasurer());
            sut.Render(null);
            var addRequestedCount = 0;
            sut.AddRequested = () => addRequestedCount++;

            FindAddButton(flowRoot)!.onClick.Invoke();

            Assert.That(addRequestedCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene]
        public void ClickAddButton_AfterARerender_ReportsAnAddRequest()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            using var sut = new TagFlow(flowRoot, Metrics, new StubItemWidthMeasurer());
            sut.Render(new[] { "tag-a" });
            sut.Render(new[] { "tag-a", "tag-b" });
            var addRequestedCount = 0;
            sut.AddRequested = () => addRequestedCount++;

            FindAddButton(flowRoot)!.onClick.Invoke();

            Assert.That(addRequestedCount, Is.EqualTo(1));
        }

        // --- SetInteractable ---

        [Test]
        [CreateScene]
        public void SetInteractable_False_TagCellsAndTheAddButtonAreNotInteractable()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            using var sut = new TagFlow(flowRoot, Metrics, new StubItemWidthMeasurer());
            sut.Render(new[] { "regression" });

            sut.SetInteractable(false);

            Assert.That(FindTagButtons(flowRoot).Select(b => b.interactable), Has.All.False);
            Assert.That(FindAddButton(flowRoot)!.interactable, Is.False);
        }

        [Test]
        [CreateScene]
        public void SetInteractable_True_TagCellsAndTheAddButtonAreInteractable()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            using var sut = new TagFlow(flowRoot, Metrics, new StubItemWidthMeasurer());
            sut.Render(new[] { "regression" });
            sut.SetInteractable(false);

            sut.SetInteractable(true);

            Assert.That(FindTagButtons(flowRoot).Select(b => b.interactable), Has.All.True);
            Assert.That(FindAddButton(flowRoot)!.interactable, Is.True);
        }

        // --- Dispose ---

        [Test]
        [CreateScene]
        public async Task Dispose_Always_DestroysTheRenderedRowsAndCells()
        {
            var flowRoot = CreateFlowRoot(Metrics.RowHeight);
            // Not a using declaration: Dispose() is the action under test, so it must run explicitly
            // before the assertions; [CreateScene] tears down the objects if the test fails early.
            var sut = new TagFlow(flowRoot, Metrics, new StubItemWidthMeasurer());
            sut.Render(new[] { "regression" });

            // IDISP017 (prefer using) does not fit: the explicit Dispose() call is the action under test.
#pragma warning disable IDISP017
            sut.Dispose();
#pragma warning restore IDISP017
            await Awaitable.NextFrameAsync(); // Destroy() is deferred to end-of-frame

            Assert.That(FindTagButtons(flowRoot), Is.Empty);
            Assert.That(FindAddButton(flowRoot), Is.Null);
        }
    }
}
