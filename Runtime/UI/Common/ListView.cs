// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI.Common
{
    /// <summary>
    /// Scrollable list of single-line rows, each with a leading checkbox Toggle, a primary label,
    /// and a right-aligned secondary label. Rows are not selectable; the checked state of the
    /// Toggles is the only selection model. Reusable by any dialog that hosts a ScrollRect.
    /// </summary>
    internal sealed class ListView : IDisposable
    {
        /// <summary>
        /// Raised whenever the set of checked rows may have changed: an individual row Toggle,
        /// <see cref="SetAllChecked"/>, or <see cref="Render"/> (which resets every row to off).
        /// </summary>
        public Action? CheckedChanged { get; set; }

        private readonly ScrollRect _scroll;
        private readonly RectTransform _content;
        private readonly GameObject _cellPrefab;

        internal ListView(ScrollRect scroll, ListViewMetrics metrics, IItemWidthMeasurer? measurer = null)
        {
            _scroll = scroll;
            _content = scroll.content;
            _cellPrefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ListViewCell");
        }

        /// <summary>
        /// Attaches to the ScrollRect named <paramref name="scrollRectName"/> under
        /// <paramref name="dialogRoot"/>. Resolved by name, not by type alone, because a host
        /// dialog can have more than one ScrollRect (e.g. a Dropdown's popup template).
        /// </summary>
        public static ListView AttachTo(GameObject dialogRoot, string scrollRectName) =>
            new(dialogRoot.GetComponentsInChildren<ScrollRect>().First(x => x.name == scrollRectName),
                ListViewMetrics.Default);

        public int CheckedCount => Toggles.Count(x => x.isOn);

        public IEnumerable<int> CheckedIndices =>
            Toggles.Select((toggle, index) => (toggle, index)).Where(x => x.toggle.isOn).Select(x => x.index);

        // Derived from the content hierarchy instead of a parallel List<Toggle> field: Render's
        // detach-then-destroy keeps the children exactly the live rows in item order, and a cached
        // list would go stale (destroyed references) across rebuilds.
        private IEnumerable<Toggle> Toggles => _content.Cast<Transform>().Select(x => x.GetComponent<Toggle>());

        /// <summary>
        /// Rebuilds the rows from <paramref name="items"/>. Every row starts unchecked.
        /// </summary>
        public void Render(IReadOnlyList<ListViewItem> items)
        {
            foreach (var child in _content.Cast<Transform>().ToArray())
            {
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }

            foreach (var item in items)
            {
                var cellGo = Object.Instantiate(_cellPrefab, _content, false);
                cellGo.name = item.RowName;

                var labels = cellGo.GetComponentsInChildren<Text>();
                labels.First(x => x.name == "PrimaryLabel").text = item.PrimaryText;
                labels.First(x => x.name == "SecondaryLabel").text = item.SecondaryText;

                cellGo.GetComponent<Toggle>().onValueChanged.AddListener(_ => CheckedChanged?.Invoke());
            }

            if (items.Count > 0)
            {
                // VerticalLayoutGroup.preferredHeight is a value cached by CalculateLayoutInputVertical(),
                // which only runs during an actual layout rebuild pass -- reading LayoutUtility.GetPreferredHeight
                // without forcing one first would see a stale (usually zero) value.
                LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
                var contentHeight = LayoutUtility.GetPreferredHeight(_content);
                _content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, contentHeight);
                _scroll.verticalNormalizedPosition = 1f;
            }

            CheckedChanged?.Invoke();
        }

        /// <summary>
        /// Checks or unchecks every row at once (Select all / Deselect all).
        /// </summary>
        public void SetAllChecked(bool isOn)
        {
            foreach (var toggle in Toggles)
            {
                // SetIsOnWithoutNotify: firing onValueChanged per row would invoke CheckedChanged
                // N times for one user action; a single notification below is enough.
                toggle.SetIsOnWithoutNotify(isOn);
            }

            CheckedChanged?.Invoke();
        }

        public void Dispose()
        {
        }
    }
}
