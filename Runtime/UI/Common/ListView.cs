// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using Ukai.Extensions;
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
    /// and a right-aligned secondary label. Rows are not selectable; the checked state (kept per
    /// item index, independent of the live Toggles) is the only selection model. Row GameObjects
    /// are recycled: only the rows intersecting the viewport exist under the ScrollRect content,
    /// and scrolling rebinds pooled cells. Reusable by any dialog that hosts a ScrollRect.
    /// </summary>
    internal sealed class ListView : IDisposable
    {
        private const string PooledCellName = "ListViewCell";
        private const string PoolRootName = "ListViewCellPool";
        private const string ClickAreaName = "ClickArea";

        /// <summary>
        /// Raised whenever the set of checked rows may have changed: an individual row Toggle,
        /// <see cref="SetAllChecked"/>, or <see cref="Render"/> (which resets every row to off).
        /// Never raised by scrolling: rebinding restores toggles without notification.
        /// </summary>
        public Action? CheckedChanged { get; set; }

        /// <summary>
        /// Raised when a row is double-clicked anywhere in its body, with the index of the bound
        /// item (index into the last rendered list). Independent of the checked state: a
        /// double-click on the checkbox area also flips the row's Toggle twice, raising
        /// <see cref="CheckedChanged"/> twice with no net change; a double-click elsewhere in the
        /// row never touches the checked state at all.
        /// </summary>
        public Action<int>? ItemDoubleClicked { get; set; }

        private readonly ScrollRect _scroll;
        private readonly RectTransform _content;
        private readonly ListViewMetrics _metrics;
        private readonly IItemWidthMeasurer _measurer;
        private readonly GameObject _cellPrefab;
        private readonly Transform _poolRoot;

        private IReadOnlyList<ListViewItem> _items = Array.Empty<ListViewItem>();
        private readonly HashSet<int> _checked = new();
        private readonly Dictionary<int, Cell> _bound = new();

        private readonly Stack<Cell> _pool = new();

        // Reused so the eviction sweep in UpdateWindow allocates nothing per window shift.
        private readonly List<int> _evictScratch = new();
        private ListViewVisibleRange _window;
        private bool _disposed;

        internal ListView(ScrollRect scroll, ListViewMetrics metrics, IItemWidthMeasurer? measurer = null)
        {
            _scroll = scroll;
            _content = scroll.content;
            _metrics = metrics;
            _measurer = measurer ?? new LayoutItemWidthMeasurer();
            _cellPrefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ListViewCell");

            // Parked cells inherit inactivity from this always-inactive root (no per-cell SetActive
            // bookkeeping), and parking them outside the content keeps the content's children exactly
            // the bound, visible rows in display order.
            _poolRoot = new GameObject(PoolRootName, typeof(RectTransform)).transform;
            _poolRoot.SetParent(_scroll.transform, false);
            _poolRoot.gameObject.SetActive(false);

            _scroll.onValueChanged.AddListener(OnScrollChanged);
            // A freshly enabled ScrollRect swallows the first scroll: its LateUpdate runs the pending
            // initial Rebuild(PostLayout), which syncs the "previous position" to the already-moved
            // content, so onValueChanged never fires for that movement. Flushing the pending rebuild
            // here, while the content is still at rest, keeps the first real scroll observable.
            // A no-op when a Canvas has already rebuilt this ScrollRect.
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>
        /// Attaches to the ScrollRect named <paramref name="scrollRectName"/> under
        /// <paramref name="dialogRoot"/>. Resolved by name, not by type alone, because a host
        /// dialog can have more than one ScrollRect (e.g. a Dropdown's popup template).
        /// </summary>
        public static ListView AttachTo(GameObject dialogRoot, string scrollRectName) =>
            new(dialogRoot.GetComponentInChildrenByName<ScrollRect>(scrollRectName), ListViewMetrics.Default);

        public int CheckedCount => _checked.Count;

        /// <summary>Checked item indices in ascending order (indices into the last rendered list).</summary>
        public IReadOnlyList<int> CheckedIndices
        {
            get
            {
                var indices = new List<int>(_checked);
                indices.Sort();
                return indices;
            }
        }

        /// <summary>
        /// Rebuilds the rows from <paramref name="items"/>. Every row starts unchecked and the list
        /// is scrolled back to the top.
        /// </summary>
        public void Render(IReadOnlyList<ListViewItem> items)
        {
            _items = items;
            _checked.Clear();
            ReturnAllBoundCells();

            _content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                ListViewLayout.MeasureContentHeight(items.Count, _metrics));
            // Set directly instead of via verticalNormalizedPosition: the ScrollRect recalculates its
            // bounds only in its own LateUpdate, so a normalized set here would act on stale bounds.
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, 0f);

            _window = new ListViewVisibleRange(firstIndex: 0, count: 0);
            UpdateWindow();

            CheckedChanged?.Invoke();
        }

        /// <summary>
        /// Checks or unchecks every row at once (Select all / Deselect all), including the rows
        /// currently scrolled out of view.
        /// </summary>
        public void SetAllChecked(bool isOn)
        {
            _checked.Clear();
            if (isOn)
            {
                for (var index = 0; index < _items.Count; index++)
                {
                    _checked.Add(index);
                }
            }

            foreach (var cell in _bound.Values)
            {
                // SetIsOnWithoutNotify: firing onValueChanged per row would invoke CheckedChanged
                // N times for one user action; a single notification below is enough.
                cell.Toggle.SetIsOnWithoutNotify(isOn);
            }

            CheckedChanged?.Invoke();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            // Unity-null-guarded: the host may destroy the ScrollRect hierarchy before disposing us.
            if (_scroll != null)
            {
                _scroll.onValueChanged.RemoveListener(OnScrollChanged);
            }

            foreach (var cell in _bound.Values)
            {
                if (cell.Root != null)
                {
                    Object.Destroy(cell.Root.gameObject);
                }
            }

            _bound.Clear();

            // Parked cells are children of the pool root and are destroyed along with it.
            _pool.Clear();
            if (_poolRoot != null)
            {
                Object.Destroy(_poolRoot.gameObject);
            }
        }

        private void OnScrollChanged(Vector2 _) => UpdateWindow();

        private float ScrollOffset => MathF.Max(0f, _content.anchoredPosition.y);

        private float ViewportHeight
        {
            get
            {
                // The viewport is anchor-driven (full stretch), so its rect resolves even before the
                // first layout pass; fall back to the ScrollRect's own rect if it still reads 0.
                var height = _scroll.viewport != null ? _scroll.viewport.rect.height : 0f;
                return height > 0f ? height : ((RectTransform)_scroll.transform).rect.height;
            }
        }

        private void UpdateWindow()
        {
            var window = ListViewLayout.VisibleRange(ScrollOffset, ViewportHeight, _items.Count, _metrics);
            if (window.Equals(_window))
            {
                return;
            }

            _window = window;

            // Return does not touch _bound, so cells can be returned during the enumeration; only the
            // key removal is deferred to the scratch list.
            _evictScratch.Clear();
            foreach (var pair in _bound)
            {
                if (pair.Key < window.FirstIndex || pair.Key >= window.FirstIndex + window.Count)
                {
                    _evictScratch.Add(pair.Key);
                    Return(pair.Value);
                }
            }

            foreach (var index in _evictScratch)
            {
                _bound.Remove(index);
            }

            for (var offset = 0; offset < window.Count; offset++)
            {
                var index = window.FirstIndex + offset;
                if (!_bound.TryGetValue(index, out var cell))
                {
                    cell = Rent();
                    Bind(cell, index);
                    _bound.Add(index, cell);
                }

                // Keep the content's children in display order so consumers (and tests) can read the
                // visible rows by child enumeration.
                cell.Root.SetSiblingIndex(offset);
            }
        }

        private void Bind(Cell cell, int index)
        {
            var item = _items[index];
            cell.Root.name = item.RowName;
            cell.PrimaryLabel.text = item.PrimaryText;
            cell.SecondaryLabel.text = item.SecondaryText;

            var secondaryRect = (RectTransform)cell.SecondaryLabel.transform;
            // Empty text skips the measurer entirely: its rect-width fallback would report the authored
            // (maximum) width for a text that renders nothing.
            var measuredWidth = string.IsNullOrEmpty(item.SecondaryText)
                ? 0f
                : _measurer.MeasureWidth(secondaryRect);
            var labelLayout = ListViewLayout.LayoutLabels(measuredWidth, _metrics);
            secondaryRect.sizeDelta = new Vector2(labelLayout.SecondaryWidth, secondaryRect.sizeDelta.y);
            var primaryRect = (RectTransform)cell.PrimaryLabel.transform;
            primaryRect.offsetMin = new Vector2(_metrics.PrimaryLeftInset, primaryRect.offsetMin.y);
            primaryRect.offsetMax = new Vector2(-labelLayout.PrimaryRightInset, primaryRect.offsetMax.y);

            cell.Root.anchoredPosition = new Vector2((_metrics.PaddingLeft - _metrics.PaddingRight) / 2f,
                -ListViewLayout.RowTop(index, _metrics));

            cell.BoundIndex = index;
            // Without-notify: restoring a re-entering row's checked state is not a change, so
            // scrolling must never raise CheckedChanged.
            cell.Toggle.SetIsOnWithoutNotify(_checked.Contains(index));
        }

        private Cell Rent()
        {
            if (_pool.Count == 0)
            {
                return CreateCell();
            }

            var cell = _pool.Pop();
            cell.Root.SetParent(_content, false);
            return cell;
        }

        private void Return(Cell cell)
        {
            cell.BoundIndex = Cell.UnboundIndex;
            // The neutral name prevents a stale RowName on a parked cell from matching a name-based
            // row lookup.
            cell.Root.name = PooledCellName;
            cell.Root.SetParent(_poolRoot, false);
            _pool.Push(cell);
        }

        private void ReturnAllBoundCells()
        {
            foreach (var cell in _bound.Values)
            {
                Return(cell);
            }

            _bound.Clear();
        }

        private Cell CreateCell()
        {
            var cellGo = Object.Instantiate(_cellPrefab, _content, false);
            var root = (RectTransform)cellGo.transform;
            // The prefab is authored as a free-standing rect; rows are placed by arithmetic, so
            // re-anchor to top-stretch and inset by the host's horizontal padding.
            root.anchorMin = new Vector2(0f, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = new Vector2(-(_metrics.PaddingLeft + _metrics.PaddingRight), _metrics.RowHeight);

            var cell = new Cell(root, cellGo.GetComponent<Toggle>(),
                cellGo.GetComponentInChildrenByName<Text>("PrimaryLabel"),
                cellGo.GetComponentInChildrenByName<Text>("SecondaryLabel"));
            // One listener per cell for its whole life; rebinding only mutates BoundIndex, so
            // listeners never accumulate across rebinds.
            cell.Toggle.onValueChanged.AddListener(isOn => OnToggleChanged(cell, isOn));

            void OnDoubleClicked()
            {
                if (cell.BoundIndex == Cell.UnboundIndex)
                {
                    return;
                }

                ItemDoubleClicked?.Invoke(cell.BoundIndex);
            }

            // Two handlers, not one: ClickArea (the row-body raycast surface) has no Selectable of
            // its own, so a double-click there never reaches the root. The root's own handler still
            // covers double-clicks on the checkbox, which bubble there as before.
            cellGo.AddComponent<DoubleClickHandler>().DoubleClicked = OnDoubleClicked;
            root.Find(ClickAreaName).gameObject.AddComponent<DoubleClickHandler>().DoubleClicked = OnDoubleClicked;
            return cell;
        }

        private void OnToggleChanged(Cell cell, bool isOn)
        {
            if (cell.BoundIndex == Cell.UnboundIndex)
            {
                return;
            }

            if (isOn)
            {
                _checked.Add(cell.BoundIndex);
            }
            else
            {
                _checked.Remove(cell.BoundIndex);
            }

            CheckedChanged?.Invoke();
        }

        /// <summary>
        /// Per-cell component cache plus the bound item index, so Toggle events can be translated
        /// to item indices without hierarchy lookups.
        /// </summary>
        private sealed class Cell
        {
            internal const int UnboundIndex = -1;

            internal RectTransform Root { get; }
            internal Toggle Toggle { get; }
            internal Text PrimaryLabel { get; }
            internal Text SecondaryLabel { get; }
            internal int BoundIndex { get; set; } = UnboundIndex;

            internal Cell(RectTransform root, Toggle toggle, Text primaryLabel, Text secondaryLabel)
            {
                Root = root;
                Toggle = toggle;
                PrimaryLabel = primaryLabel;
                SecondaryLabel = secondaryLabel;
            }
        }
    }
}
