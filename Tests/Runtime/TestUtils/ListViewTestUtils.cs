// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using TestHelper.UI.Paginators;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.TestUtils
{
    /// <summary>
    /// Helpers for driving the <c>Ukai.UI.Common.ListView</c> row protocol from play-mode tests,
    /// shared by every fixture that renders a ListView. Rows are virtualized: only the rows
    /// intersecting the viewport exist under the ScrollRect content, so callers must not assume
    /// one row per rendered item.
    /// </summary>
    internal static class ListViewTestUtils
    {
        private static readonly GameObjectFinder s_finder = new(0.5D);

        /// <summary>
        /// Finds a Button by name without the reachability check, to assert its state (e.g., a
        /// ListView-gated button's <c>interactable</c>).
        /// </summary>
        internal static async UniTask<Button> FindButtonAsync(string name)
        {
            var result = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), name), reachable: false);
            return result.GameObject.GetComponent<Button>();
        }

        /// <summary>
        /// Finds a row by its row name without the reachability check.
        /// </summary>
        internal static async UniTask<GameObject> FindRowAsync(string rowName)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Toggle), name: rowName);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, reachable: false);
            return finderResult.GameObject;
        }

        /// <summary>
        /// Toggles the named row's checkbox in the named ScrollRect.
        /// </summary>
        internal static async UniTask ToggleRowAsync(string scrollRectName, string rowName)
        {
            // Paginator: rows are virtualized and the target row can start below the scroll fold,
            // so the finder must scroll it into view before the reachability check.
            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), scrollRectName), reachable: false);
            var paginator = new UguiScrollRectPaginator(scrollResult.GameObject.GetComponent<ScrollRect>());

            var matcher = new ComponentMatcher(componentType: typeof(Toggle), name: rowName);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true, paginator: paginator);

            var toggleOperator = new UguiToggleOperator();
            await toggleOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);
        }

        /// <summary>
        /// Returns the row's primary and secondary label texts (the ListView cell prefab's
        /// label-name contract).
        /// </summary>
        internal static (string PrimaryText, string SecondaryText) GetRowTexts(GameObject row)
        {
            var texts = row.GetComponentsInChildren<Text>(true);
            return (
                texts.First(t => t.name == "PrimaryLabel").text,
                texts.First(t => t.name == "SecondaryLabel").text);
        }

        /// <summary>
        /// Returns the rows currently bound under the named ScrollRect content. The list view
        /// recycles rows, so these are only the rows intersecting the viewport -- callers must not
        /// assume one row per rendered item.
        /// </summary>
        internal static async UniTask<List<GameObject>> GetRowsAsync(string contentName)
        {
            var contentResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(RectTransform), contentName), reachable: false);
            var content = contentResult.GameObject.GetComponent<RectTransform>();

            var rows = new List<GameObject>();
            for (var i = 0; i < content.childCount; i++)
                rows.Add(content.GetChild(i).gameObject);
            return rows;
        }

        /// <summary>
        /// Returns the toggles of the rows currently bound under the named ScrollRect content (see
        /// <see cref="GetRowsAsync"/> for the virtualization caveat).
        /// </summary>
        internal static async UniTask<List<Toggle>> GetRowTogglesAsync(string contentName)
        {
            var rows = await GetRowsAsync(contentName);
            return rows.Select(row => row.GetComponent<Toggle>()).ToList();
        }
    }
}
