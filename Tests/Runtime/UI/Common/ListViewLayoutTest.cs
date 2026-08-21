// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using NUnit.Framework;

namespace Ukai.UI.Common
{
    [TestFixture]
    public class ListViewLayoutTest
    {
        // Round, mutually distinct values make the arithmetic easy to verify by hand and catch
        // swapped-metric bugs (e.g. top vs. bottom padding); unrelated to any prefab authoring.
        // Row pitch = rowHeight 20 + rowSpacing 5 = 25.
        private static readonly ListViewMetrics Metrics = new(paddingLeft: 2f, paddingRight: 3f, paddingTop: 7f,
            paddingBottom: 11f, rowHeight: 20f, rowSpacing: 5f, primaryLeftInset: 24f, labelGap: 4f,
            labelRightMargin: 6f, maxSecondaryWidth: 104f);

        // --- MeasureContentHeight ---

        [TestCase(0)]
        [TestCase(-1)]
        public void MeasureContentHeight_NonPositiveItemCount_ReturnsTheVerticalPaddingOnly(int itemCount)
        {
            var actual = ListViewLayout.MeasureContentHeight(itemCount, Metrics);

            Assert.That(actual, Is.EqualTo(18f)); // paddingTop 7 + paddingBottom 11
        }

        [Test]
        public void MeasureContentHeight_SingleItem_ReturnsTheVerticalPaddingPlusOneRowHeight()
        {
            var actual = ListViewLayout.MeasureContentHeight(1, Metrics);

            Assert.That(actual, Is.EqualTo(38f)); // paddingTop 7 + rowHeight 20 + paddingBottom 11
        }

        [TestCase(2)]
        [TestCase(3)]
        public void MeasureContentHeight_MultipleItems_AddsOneRowSpacingBetweenEachRow(int itemCount)
        {
            var actual = ListViewLayout.MeasureContentHeight(itemCount, Metrics);

            var verticalPaddingPlusRowHeights = 18f + itemCount * 20f;
            var expectedSpacingTotal = (itemCount - 1) * 5f;
            Assert.That(actual - verticalPaddingPlusRowHeights, Is.EqualTo(expectedSpacingTotal).Within(0.001f));
        }

        // --- RowTop ---

        [Test]
        public void RowTop_FirstIndex_ReturnsTheTopPadding()
        {
            var actual = ListViewLayout.RowTop(0, Metrics);

            Assert.That(actual, Is.EqualTo(7f)); // paddingTop
        }

        [TestCase(1)]
        [TestCase(3)]
        public void RowTop_SubsequentIndex_AddsOneRowPitchPerIndex(int index)
        {
            var actual = ListViewLayout.RowTop(index, Metrics);

            Assert.That(actual - 7f, Is.EqualTo(index * 25f).Within(0.001f)); // paddingTop 7, pitch 25
        }

        // --- VisibleRange ---

        [TestCase(0)]
        [TestCase(-1)]
        public void VisibleRange_NonPositiveItemCount_ReturnsAnEmptyRange(int itemCount)
        {
            var actual = ListViewLayout.VisibleRange(0f, 100f, itemCount, Metrics);

            Assert.That(actual, Is.EqualTo(new ListViewVisibleRange(firstIndex: 0, count: 0)));
        }

        [Test]
        public void VisibleRange_ScrolledToTheTop_StartsAtTheFirstItem()
        {
            var actual = ListViewLayout.VisibleRange(0f, 100f, 20, Metrics);

            // Compared as a range (borrowing the actual count) rather than reading FirstIndex directly:
            // the expected first index is 0, which a default-initialized range satisfies vacuously, so a
            // bare property read could pass without VisibleRange computing anything. The count itself is
            // pinned by the other VisibleRange cases.
            Assert.That(actual, Is.EqualTo(new ListViewVisibleRange(firstIndex: 0, count: actual.Count)));
        }

        [TestCase(-50f)]
        [TestCase(float.NaN)]
        public void VisibleRange_NegativeOrNaNScrollOffset_StartsAtTheFirstItem(float scrollOffset)
        {
            var actual = ListViewLayout.VisibleRange(scrollOffset, 100f, 20, Metrics);

            // Range equality with the actual count, for the same reason as in
            // VisibleRange_ScrolledToTheTop_StartsAtTheFirstItem.
            Assert.That(actual, Is.EqualTo(new ListViewVisibleRange(firstIndex: 0, count: actual.Count)));
        }

        [Test]
        public void VisibleRange_ScrolledIntoTheMiddleOfTheContent_SpansTheRowsIntersectingTheViewport()
        {
            // Window [90, 190): row 3 spans [82, 102) and contains the top edge 90;
            // row 7 spans [182, 202) and contains the bottom edge 190.
            var actual = ListViewLayout.VisibleRange(90f, 100f, 20, Metrics);

            Assert.That(actual.FirstIndex, Is.EqualTo(3), "first index (the row at the top edge)");
            Assert.That(actual.FirstIndex + actual.Count, Is.GreaterThanOrEqualTo(8),
                "range end (reaches at least the row at the bottom edge)");
        }

        [Test]
        public void VisibleRange_ScrollOffsetPastTheEndOfTheContent_ReturnsTheLastItemOnly()
        {
            // 10 items make the content 263 high; offset 400 is far past the end.
            var actual = ListViewLayout.VisibleRange(400f, 100f, 10, Metrics);

            Assert.That(actual, Is.EqualTo(new ListViewVisibleRange(firstIndex: 9, count: 1)));
        }

        [Test]
        public void VisibleRange_ViewportShorterThanTheContent_ReturnsFewerItemsThanTheItemCount()
        {
            // 20 items make the content 518 high, far taller than the 100-high viewport.
            var actual = ListViewLayout.VisibleRange(0f, 100f, 20, Metrics);

            Assert.That(actual.Count, Is.GreaterThan(0).And.LessThan(20));
        }

        [Test]
        public void VisibleRange_ViewportTallerThanTheContent_ReturnsEveryItem()
        {
            // 3 items make the content 88 high, well within the 500-high viewport.
            var actual = ListViewLayout.VisibleRange(0f, 500f, 3, Metrics);

            Assert.That(actual, Is.EqualTo(new ListViewVisibleRange(firstIndex: 0, count: 3)));
        }

        // --- LayoutLabels ---

        [TestCase(0f)]
        [TestCase(-10f)]
        [TestCase(float.NaN)]
        public void LayoutLabels_NonPositiveOrNaNMeasuredWidth_ReturnsZeroSecondaryWidthAndNoSecondaryReservation(
            float measuredSecondaryWidth)
        {
            var actual = ListViewLayout.LayoutLabels(measuredSecondaryWidth, Metrics);

            Assert.That(actual.SecondaryWidth, Is.EqualTo(0f), "secondary width");
            Assert.That(actual.PrimaryRightInset, Is.EqualTo(6f), "primary right inset (labelRightMargin only)");
        }

        [TestCase(1f)]
        [TestCase(104f)]
        public void
            LayoutLabels_MeasuredWidthWithinTheMaximum_ReturnsTheMeasuredSecondaryWidthAndReservesItInThePrimaryRightInset(
                float measuredSecondaryWidth)
        {
            var actual = ListViewLayout.LayoutLabels(measuredSecondaryWidth, Metrics);

            Assert.That(actual.SecondaryWidth, Is.EqualTo(measuredSecondaryWidth), "secondary width");
            // labelRightMargin 6 + secondary width + labelGap 4
            Assert.That(actual.PrimaryRightInset, Is.EqualTo(6f + measuredSecondaryWidth + 4f),
                "primary right inset");
        }

        [TestCase(105f)]
        [TestCase(500f)]
        public void
            LayoutLabels_MeasuredWidthAboveTheMaximum_ReturnsTheMaximumSecondaryWidthAndReservesItInThePrimaryRightInset(
                float measuredSecondaryWidth)
        {
            var actual = ListViewLayout.LayoutLabels(measuredSecondaryWidth, Metrics);

            Assert.That(actual.SecondaryWidth, Is.EqualTo(104f), "secondary width (maxSecondaryWidth)");
            // labelRightMargin 6 + maxSecondaryWidth 104 + labelGap 4
            Assert.That(actual.PrimaryRightInset, Is.EqualTo(114f), "primary right inset");
        }
    }
}
