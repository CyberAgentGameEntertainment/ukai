// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Linq;
using NUnit.Framework;
using Ukai.Internals;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.Editor.UI
{
    [TestFixture]
    public class TagFlowPrefabConsistencyTest
    {
        private static GameObject LoadPrefab(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Packages/jp.co.cyberagent.ukai/Resources/jp.co.cyberagent.ukai/Prefabs/{name}.prefab");

        private static Transform FindTagFlow(GameObject hostPrefab) =>
            hostPrefab.GetComponentsInChildren<Transform>(true).First(t => t.name == "TagFlow");

        [TestCase("MetadataDialog")]
        [TestCase("ConditionsDialog")]
        public void TagFlowInHostPrefab_UsableRowWidthEqualsDefaultMetricsRowWidth(string hostPrefabName)
        {
            var tagFlow = FindTagFlow(LoadPrefab(hostPrefabName));
            var rectTransform = (RectTransform)tagFlow;
            var layoutGroup = tagFlow.GetComponent<VerticalLayoutGroup>();

            var usableWidth = rectTransform.rect.width - layoutGroup.padding.left - layoutGroup.padding.right;

            Assert.That(usableWidth, Is.EqualTo(TagFlowMetrics.Default.RowWidth).Within(0.01f));
        }

        [TestCase("MetadataDialog")]
        [TestCase("ConditionsDialog")]
        public void TagFlowInHostPrefab_RowSpacingEqualsDefaultMetricsRowSpacing(string hostPrefabName)
        {
            var tagFlow = FindTagFlow(LoadPrefab(hostPrefabName));
            var layoutGroup = tagFlow.GetComponent<VerticalLayoutGroup>();

            Assert.That(layoutGroup.spacing, Is.EqualTo(TagFlowMetrics.Default.RowSpacing));
        }

        [Test]
        public void TagFlowRowPrefab_ItemSpacingEqualsDefaultMetricsItemSpacing()
        {
            var rowPrefab = LoadPrefab("TagFlowRow");
            var layoutGroup = rowPrefab.GetComponent<HorizontalLayoutGroup>();

            Assert.That(layoutGroup.spacing, Is.EqualTo(TagFlowMetrics.Default.ItemSpacing));
        }

        [Test]
        public void TagFlowRowPrefab_HeightEqualsDefaultMetricsRowHeight()
        {
            var rowPrefab = LoadPrefab("TagFlowRow");
            var rectTransform = rowPrefab.GetComponent<RectTransform>();

            Assert.That(rectTransform.rect.height, Is.EqualTo(TagFlowMetrics.Default.RowHeight));
        }

        [TestCase("TagLinkCell")]
        [TestCase("TagAddButtonCell")]
        public void TagFlowItemPrefab_HeightEqualsDefaultMetricsRowHeight(string itemPrefabName)
        {
            var itemPrefab = LoadPrefab(itemPrefabName);
            var rectTransform = itemPrefab.GetComponent<RectTransform>();

            Assert.That(rectTransform.rect.height, Is.EqualTo(TagFlowMetrics.Default.RowHeight));
        }
    }
}
