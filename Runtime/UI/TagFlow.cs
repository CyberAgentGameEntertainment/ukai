// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Ukai.Internals;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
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
        private readonly ITagFlowItemMeasurer _measurer;
        private readonly GameObject _rowPrefab;
        private readonly GameObject _tagCellPrefab;
        private readonly GameObject _addButtonInstance;

        /// <param name="flowRoot">The "TagFlow" RectTransform authored in the host prefab (a VerticalLayoutGroup).</param>
        /// <param name="metrics">Row-wrapping metrics matching the host prefab's authoring.</param>
        /// <param name="measurer">Null uses <see cref="LayoutTagFlowItemMeasurer"/>.</param>
        internal TagFlow(RectTransform flowRoot, TagFlowMetrics metrics, ITagFlowItemMeasurer? measurer = null)
        {
            _flowRoot = flowRoot;
            _metrics = metrics;
            _measurer = measurer ?? new LayoutTagFlowItemMeasurer();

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

        /// <summary>Invoked when the <c>[+ Add]</c> button is clicked.</summary>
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
            var previousHeight = _flowRoot.sizeDelta.y;
            var effectiveTags = tags ?? Array.Empty<string>();

            // Park the persistent add button directly under flowRoot before destroying old rows -- it
            // may currently live inside one of them, and Destroy would otherwise take it down too.
            _addButtonInstance.transform.SetParent(_flowRoot, false);

            RemoveOldRows();

            var tagCells = effectiveTags.Select(CreateTagCell).ToList();
            var items = tagCells.Select(cell => cell.transform).Append(_addButtonInstance.transform).ToList();

            var widths = new List<float>(items.Count);
            foreach (var item in items)
            {
                var itemRt = (RectTransform)item;
                var clampedWidth = Mathf.Min(_measurer.MeasureWidth(itemRt), _metrics.RowWidth);
                itemRt.sizeDelta = new Vector2(clampedWidth, itemRt.sizeDelta.y);
                widths.Add(clampedWidth);
            }

            var rowAssignments = TagFlowLayout.AssignRows(widths, _metrics);
            var rowCount = TagFlowLayout.CountRows(rowAssignments);
            var rows = new RectTransform[rowCount];
            for (var i = 0; i < rowCount; i++)
            {
                var rowGo = Object.Instantiate(_rowPrefab, _flowRoot, false);
                rowGo.name = $"{RowPrefix}{i}";
                rows[i] = (RectTransform)rowGo.transform;
            }

            for (var i = 0; i < items.Count; i++)
            {
                items[i].SetParent(rows[rowAssignments[i]], false);
            }

            var newHeight = TagFlowLayout.MeasureHeight(rowCount, _metrics);
            _flowRoot.sizeDelta = new Vector2(_flowRoot.sizeDelta.x, newHeight);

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
            var rectTransforms = dialogRoot.GetComponentsInChildren<RectTransform>(true);
            var dialogBackground = rectTransforms.First(t => t.name == "DialogBackground");
            var dialogBody = rectTransforms.First(t => t.name == "DialogBody");
            var tagFlowRoot = rectTransforms.First(t => t.name == "TagFlow");

            var bodyResizer = new DialogBodyResizer(dialogBody, dialogBackground);
            return new TagFlow(tagFlowRoot, TagFlowMetrics.Default) { HeightChanged = bodyResizer.Grow };
        }

        /// <summary>Gates every tag <c>Button</c> and the <c>[+ Add]</c> <c>Button</c>.</summary>
        internal void SetInteractable(bool interactable)
        {
            foreach (var button in _flowRoot.GetComponentsInChildren<Button>(true))
            {
                button.interactable = interactable;
            }
        }

        public void Dispose()
        {
            foreach (var child in _flowRoot.Cast<Transform>().ToArray())
            {
                Object.Destroy(child.gameObject);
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
            // soon-to-be-destroyed children.
            foreach (var row in _flowRoot.Cast<Transform>().Where(t => t.name.StartsWith(RowPrefix)).ToArray())
            {
                row.SetParent(null, false);
                Object.Destroy(row.gameObject);
            }
        }
    }
}
