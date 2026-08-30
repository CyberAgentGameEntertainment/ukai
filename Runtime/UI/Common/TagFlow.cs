// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using Ukai.Extensions;
using Ukai.Internals;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI.Common
{
    /// <summary>
    /// View-only tag row-flow widget shared by <c>MetadataDialog</c> and <c>DownloadDialog</c>. Renders
    /// the list it's handed, reports clicks, reports its own height change. Never owns the tag model;
    /// all policy (confirm-or-not, dedupe, ordering, persistence) stays in the host.
    /// </summary>
    internal sealed class TagFlow : IDisposable
    {
        private const float HeightEpsilon = 0.0001f;
        private const string RowPrefix = "TagRow";
        private const string AddButtonName = "AddTagButton";

        private readonly RectTransform _flowRoot;
        private readonly TagFlowMetrics _metrics;
        private readonly IItemWidthMeasurer _measurer;
        private readonly ScrollRect? _scrollHost;
        private readonly RectTransform? _scrollHostRect;
        private readonly GameObject _rowPrefab;
        private readonly GameObject _tagCellPrefab;
        private readonly GameObject _addButtonInstance;

        /// <summary>
        /// Builds the row-wrapped tag layout under <paramref name="flowRoot"/> and keeps it in sync on every render.
        /// </summary>
        /// <param name="flowRoot">The "TagFlow" RectTransform authored in the host prefab (a VerticalLayoutGroup).</param>
        /// <param name="metrics">Row-wrapping metrics matching the host prefab's authoring.</param>
        /// <param name="measurer">Null uses <see cref="LayoutItemWidthMeasurer"/>.</param>
        /// <param name="scrollHost">
        /// Null keeps the pre-viewport behavior: <paramref name="flowRoot"/> grows to the full content
        /// height and <see cref="HeightChanged"/> reports that height's delta. Non-null caps the visible
        /// height at <see cref="TagFlowMetrics.MaxVisibleRows"/> on this <c>ScrollRect</c>'s own
        /// <c>RectTransform</c> instead -- <paramref name="flowRoot"/> still grows to the full content
        /// height (so rows keep stacking correctly inside it), but <see cref="HeightChanged"/> reports
        /// the capped viewport height's delta, and this class scrolls the host to the bottom on every
        /// render so the last row (which always holds the add button) stays in view.
        /// </param>
        internal TagFlow(RectTransform flowRoot, TagFlowMetrics metrics, IItemWidthMeasurer? measurer = null,
            ScrollRect? scrollHost = null)
        {
            _flowRoot = flowRoot;
            _metrics = metrics;
            _measurer = measurer ?? new LayoutItemWidthMeasurer();
            _scrollHost = scrollHost;
            _scrollHostRect = scrollHost != null ? (RectTransform)scrollHost.transform : null;

            _rowPrefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/TagFlowRow");
            _tagCellPrefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/TagLinkCell");
            var addButtonPrefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/TagAddButtonCell");

            // Created once here (not per-Render) so onClick/interactable stay stable across renders --
            // only its parent row changes as the layout is rebuilt.
            _addButtonInstance = Object.Instantiate(addButtonPrefab, _flowRoot, false);
            _addButtonInstance.name = AddButtonName;
            var addButton = _addButtonInstance.GetComponent<Button>();
            addButton.onClick.AddListener(() => AddRequested?.Invoke());
        }

        /// <summary>Invoked with the clicked tag's value.</summary>
        internal Action<string>? TagClicked { get; set; }

        /// <summary>Invoked when the <c>[+]</c> button is clicked.</summary>
        internal Action? AddRequested { get; set; }

        /// <summary>Invoked with the height delta (new - previous) when a render changes the flow's height.</summary>
        internal Action<float>? HeightChanged { get; set; }

        /// <summary>The flow root's current height. The baseline on first render is the prefab height.</summary>
        internal float Height => _flowRoot.sizeDelta.y;

        /// <summary>
        /// Rebuilds rows for <paramref name="tags"/> (null == empty); raises <see cref="HeightChanged"/>
        /// when the height moved.
        /// </summary>
        internal void Render(IReadOnlyList<string>? tags)
        {
            // With a scroll host, flowRoot's own height isn't what the dialog grows by (see below) --
            // the viewport's (capped) height is, so the delta must be measured against that instead.
            var previousHeight = _scrollHostRect != null ? _scrollHostRect.sizeDelta.y : _flowRoot.sizeDelta.y;
            var effectiveTags = tags ?? Array.Empty<string>();

            // Park the persistent add button directly under flowRoot before destroying old rows -- it
            // may currently live inside one of them, and Destroy would otherwise take it down too.
            _addButtonInstance.transform.SetParent(_flowRoot, false);

            RemoveOldRows();

            var items = new List<Transform>(effectiveTags.Count + 1);
            foreach (var tag in effectiveTags)
            {
                items.Add(CreateTagCell(tag).transform);
            }

            items.Add(_addButtonInstance.transform);

            var widths = new List<float>(items.Count);
            foreach (var item in items)
            {
                var itemRt = (RectTransform)item;
                var clampedWidth = MathF.Min(_measurer.MeasureWidth(itemRt), _metrics.RowWidth);
                itemRt.sizeDelta = new Vector2(clampedWidth, itemRt.sizeDelta.y);
                widths.Add(clampedWidth);
            }

            var rowAssignments = TagFlowLayout.AssignRows(widths, _metrics);
            var rowCount = TagFlowLayout.CountRows(rowAssignments);
            var rows = new RectTransform[rowCount];
            for (var i = 0; i < rowCount; i++)
            {
                var rowGo = Object.Instantiate(_rowPrefab, _flowRoot, false);
                rowGo.name = $"{RowPrefix}{i.ToString()}";
                rows[i] = (RectTransform)rowGo.transform;
            }

            for (var i = 0; i < items.Count; i++)
            {
                items[i].SetParent(rows[rowAssignments[i]], false);
            }

            var contentHeight = TagFlowLayout.MeasureHeight(rowCount, _metrics);
            _flowRoot.sizeDelta = new Vector2(_flowRoot.sizeDelta.x, contentHeight);

            float newHeight;
            if (_scrollHostRect != null)
            {
                var viewportRows = Math.Min(rowCount, _metrics.MaxVisibleRows);
                newHeight = TagFlowLayout.MeasureHeight(viewportRows, _metrics);
                _scrollHostRect.sizeDelta = new Vector2(_scrollHostRect.sizeDelta.x, newHeight);

                // The add button is always the last item in the flow -- scrolling to the bottom keeps
                // it (and the last row) reachable instead of clipped past the viewport's far edge.
                _scrollHost!.verticalNormalizedPosition = 0f;
            }
            else
            {
                newHeight = contentHeight;
            }

            var delta = newHeight - previousHeight;
            if (Mathf.Abs(delta) > HeightEpsilon)
            {
                HeightChanged?.Invoke(delta);
            }
        }

        /// <summary>
        /// Locates "DialogBackground"/"DialogBody"/"TagFlow" under <paramref name="dialogRoot"/> (the
        /// name-scan convention this codebase's dialogs use) and builds a <see cref="TagFlow"/> wired to
        /// a <see cref="DialogBodyResizer"/> that grows the dialog on height changes -- the host does
        /// not need to keep the resizer itself, since the returned <see cref="TagFlow"/>'s
        /// <see cref="HeightChanged"/> delegate already holds the only reference it needs. Call after
        /// the host dialog's own name-scan loops -- this instantiates the "AddTagButton" child, which a
        /// <c>Button</c> scan snapshot taken afterward would otherwise misreport as unknown.
        /// </summary>
        internal static TagFlow AttachTo(GameObject dialogRoot)
        {
            var dialogBackground = dialogRoot.GetComponentInChildrenByName<RectTransform>("DialogBackground", true);
            var dialogBody = dialogRoot.GetComponentInChildrenByName<RectTransform>("DialogBody", true);
            var tagFlowRoot = dialogRoot.GetComponentInChildrenByName<RectTransform>("TagFlow", true);

            // Find (null when absent), not Get (throwing): a host prefab authored before the scroll
            // viewport was introduced has no "TagFlowScroll", and the uncapped behavior (null) is the
            // correct degrade rather than throwing.
            var scrollHost = dialogRoot.FindComponentInChildrenByName<ScrollRect>("TagFlowScroll", true);

            var bodyResizer = new DialogBodyResizer(dialogBody, dialogBackground);
            return new TagFlow(tagFlowRoot, TagFlowMetrics.Default, scrollHost: scrollHost)
                { HeightChanged = bodyResizer.Grow };
        }

        /// <summary>Gates every tag <c>Button</c> and the <c>[+]</c> <c>Button</c>.</summary>
        internal void SetInteractable(bool interactable)
        {
            var buttons = ListPool<Button>.Get();
            try
            {
                buttons.Clear(); // ListPool returns cleared lists today, but GetComponentsInChildren appends since Unity 6000.5
                _flowRoot.gameObject.GetComponentsInChildren(true, buttons);
                foreach (var button in buttons)
                {
                    button.interactable = interactable;
                }
            }
            finally
            {
                ListPool<Button>.Release(buttons);
            }
        }

        public void Dispose()
        {
            // Destroy is deferred to end-of-frame, so the children stay in place during this walk.
            for (var i = 0; i < _flowRoot.childCount; i++)
            {
                Object.Destroy(_flowRoot.GetChild(i).gameObject);
            }
        }

        private GameObject CreateTagCell(string tag)
        {
            var cellGo = Object.Instantiate(_tagCellPrefab, _flowRoot, false);
            cellGo.name = $"Tag:{tag}";
            cellGo.GetComponentInChildren<Text>().text = tag;
            cellGo.GetComponent<Button>().onClick.AddListener(() => TagClicked?.Invoke(tag));
            return cellGo;
        }

        private void RemoveOldRows()
        {
            // Detach before Destroy: Destroy() is deferred to end-of-frame, so an immediate layout
            // rebuild within this same frame would otherwise still see (and position) these phantom
            // soon-to-be-destroyed children. Backward walk: SetParent(null) removes the child from
            // _flowRoot immediately.
            for (var i = _flowRoot.childCount - 1; i >= 0; i--)
            {
                var row = _flowRoot.GetChild(i);
                if (!row.name.StartsWith(RowPrefix))
                {
                    continue;
                }

                row.SetParent(null, false);
                Object.Destroy(row.gameObject);
            }
        }
    }
}
