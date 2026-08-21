// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Linq;
using NUnit.Framework;
using Ukai.UI.Common;
using UnityEditor;
using UnityEngine;

namespace Ukai.Editor.UI.Common
{
    [TestFixture]
    public class ListViewPrefabConsistencyTest
    {
        private static GameObject LoadListViewCellPrefab() =>
            AssetDatabase.LoadAssetAtPath<GameObject>(
                "Packages/jp.co.cyberagent.ukai/Resources/jp.co.cyberagent.ukai/Prefabs/ListViewCell.prefab");

        private static RectTransform FindLabel(GameObject cellPrefab, string labelName) =>
            (RectTransform)cellPrefab.GetComponentsInChildren<Transform>(true).First(t => t.name == labelName);

        [Test]
        public void ListViewCellPrefab_HeightEqualsDefaultMetricsRowHeight()
        {
            var cellPrefab = LoadListViewCellPrefab();
            var rectTransform = cellPrefab.GetComponent<RectTransform>();

            Assert.That(rectTransform.rect.height, Is.EqualTo(ListViewMetrics.Default.RowHeight));
        }

        [Test]
        public void ListViewCellPrefab_SecondaryLabelWidthEqualsDefaultMetricsMaxSecondaryWidth()
        {
            var label = FindLabel(LoadListViewCellPrefab(), "SecondaryLabel");

            Assert.That(label.rect.width, Is.EqualTo(ListViewMetrics.Default.MaxSecondaryWidth));
        }

        [Test]
        public void ListViewCellPrefab_SecondaryLabelRightMarginEqualsDefaultMetricsLabelRightMargin()
        {
            var label = FindLabel(LoadListViewCellPrefab(), "SecondaryLabel");

            // offsetMax is measured from the anchor, so it equals the cell-right-edge distance only
            // when the label is anchored to the cell's right edge.
            Assume.That(label.anchorMax.x, Is.EqualTo(1f));
            Assert.That(-label.offsetMax.x, Is.EqualTo(ListViewMetrics.Default.LabelRightMargin));
        }

        [Test]
        public void ListViewCellPrefab_PrimaryLabelLeftInsetEqualsDefaultMetricsPrimaryLeftInset()
        {
            var label = FindLabel(LoadListViewCellPrefab(), "PrimaryLabel");

            // offsetMin is measured from the anchor, so it equals the cell-left-edge distance only
            // when the label is anchored to the cell's left edge.
            Assume.That(label.anchorMin.x, Is.EqualTo(0f));
            Assert.That(label.offsetMin.x, Is.EqualTo(ListViewMetrics.Default.PrimaryLeftInset));
        }

        [Test]
        public void ListViewCellPrefab_PrimaryLabelRightInsetEqualsTheWidestSecondaryReservationOfTheDefaultMetrics()
        {
            var label = FindLabel(LoadListViewCellPrefab(), "PrimaryLabel");

            var metrics = ListViewMetrics.Default;
            var widestSecondaryReservation = metrics.LabelRightMargin + metrics.MaxSecondaryWidth + metrics.LabelGap;
            // offsetMax is measured from the anchor, so it equals the cell-right-edge distance only
            // when the label is anchored to the cell's right edge.
            Assume.That(label.anchorMax.x, Is.EqualTo(1f));
            Assert.That(-label.offsetMax.x, Is.EqualTo(widestSecondaryReservation));
        }
    }
}
