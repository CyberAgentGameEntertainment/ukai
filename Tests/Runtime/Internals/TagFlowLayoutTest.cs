// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Ukai.Internals
{
    [TestFixture]
    public class TagFlowLayoutTest
    {
        // rowWidth=100, itemSpacing=10, rowHeight=20, rowSpacing=5: round numbers make the
        // packing arithmetic (used + ItemSpacing + width <=/> RowWidth) easy to verify by hand.
        private static readonly TagFlowMetrics Metrics = new(rowWidth: 100f, itemSpacing: 10f, rowHeight: 20f,
            rowSpacing: 5f);

        // --- AssignRows ---

        private static readonly object?[] NullOrEmptyWidthsSource =
        {
            null,
            Array.Empty<float>(),
        };

        [TestCaseSource(nameof(NullOrEmptyWidthsSource))]
        public void AssignRows_NullOrEmptyWidths_ReturnsEmptyResult(IReadOnlyList<float>? itemWidths)
        {
            var actual = TagFlowLayout.AssignRows(itemWidths, Metrics);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        public void AssignRows_ItemsFitWithinRowWidth_AssignsAllItemsToTheFirstRow()
        {
            var actual = TagFlowLayout.AssignRows(new[] { 20f, 20f, 20f }, Metrics);

            Assert.That(actual, Has.All.EqualTo(0));
        }

        [Test]
        public void AssignRows_AccumulatedWidthExactlyReachesRowWidth_AssignsItemToTheCurrentRow()
        {
            // used(50) + ItemSpacing(10) + width(40) == RowWidth(100).
            var actual = TagFlowLayout.AssignRows(new[] { 50f, 40f }, Metrics);

            Assert.That(actual[1], Is.EqualTo(actual[0]));
        }

        [Test]
        public void AssignRows_AccumulatedWidthExceedsRowWidth_AssignsItemToTheNextRow()
        {
            // used(50) + ItemSpacing(10) + width(41) == 101 > RowWidth(100).
            var actual = TagFlowLayout.AssignRows(new[] { 50f, 41f }, Metrics);

            Assert.That(actual[1], Is.EqualTo(actual[0] + 1));
        }

        [Test]
        public void AssignRows_ItemWiderThanRowWidth_AssignsThatItemToItsOwnRow()
        {
            var actual = TagFlowLayout.AssignRows(new[] { 20f, 150f, 20f }, Metrics);

            Assert.That(actual.Count(row => row == actual[1]), Is.EqualTo(1), "the wide item's row has no other item");
            Assert.That(actual[2], Is.GreaterThan(actual[1]), "the following item starts a new row");
        }

        [TestCase(-10f)]
        [TestCase(float.NaN)]
        public void AssignRows_NegativeOrNaNWidths_AssignsThoseItemsToTheRowInProgress(float width)
        {
            var actual = TagFlowLayout.AssignRows(new[] { 20f, width }, Metrics);

            Assert.That(actual[1], Is.EqualTo(actual[0]));
        }

        // --- MeasureHeight ---

        [TestCase(0)]
        [TestCase(-1)]
        public void MeasureHeight_NonPositiveRowCount_ReturnsZero(int rowCount)
        {
            var actual = TagFlowLayout.MeasureHeight(rowCount, Metrics);

            Assert.That(actual, Is.EqualTo(0f));
        }

        [Test]
        public void MeasureHeight_SingleRow_ReturnsOneRowHeight()
        {
            var actual = TagFlowLayout.MeasureHeight(1, Metrics);

            Assert.That(actual, Is.EqualTo(Metrics.RowHeight));
        }

        [TestCase(2)]
        [TestCase(3)]
        public void MeasureHeight_MultipleRows_AddsOneRowSpacingBetweenEachRow(int rowCount)
        {
            var actual = TagFlowLayout.MeasureHeight(rowCount, Metrics);

            var summedRowHeights = rowCount * Metrics.RowHeight;
            var expectedSpacingTotal = (rowCount - 1) * Metrics.RowSpacing;
            Assert.That(actual - summedRowHeights, Is.EqualTo(expectedSpacingTotal).Within(0.001f));
        }

        // --- CountRows ---

        [Test]
        public void CountRows_EmptyAssignments_ReturnsZero()
        {
            var actual = TagFlowLayout.CountRows(Array.Empty<int>());

            Assert.That(actual, Is.EqualTo(0));
        }

        [Test]
        public void CountRows_NonEmptyAssignments_ReturnsLastRowIndexPlusOne()
        {
            var actual = TagFlowLayout.CountRows(new[] { 0, 0, 1, 1, 2 });

            Assert.That(actual, Is.EqualTo(3));
        }
    }
}
