// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using Ukai.Internals;
using UnityEngine;

namespace Ukai.UI
{
    /// <summary>
    /// View-only tag row-flow widget shared by <c>MetadataDialog</c> and <c>DownloadDialog</c>. Renders
    /// the list it's handed, reports clicks, reports its own height change. Never owns the tag model;
    /// all policy (confirm-or-not, dedupe, ordering, persistence) stays in the host.
    /// </summary>
    internal sealed class TagFlow : IDisposable
    {
        /// <param name="flowRoot">The "TagFlow" RectTransform authored in the host prefab (a VerticalLayoutGroup).</param>
        /// <param name="metrics">Row-wrapping metrics matching the host prefab's authoring.</param>
        /// <param name="measurer">Null uses <see cref="LayoutTagFlowItemMeasurer"/>.</param>
        internal TagFlow(RectTransform flowRoot, TagFlowMetrics metrics, ITagFlowItemMeasurer? measurer = null)
        {
        }

        /// <summary>Invoked with the clicked tag's value.</summary>
        internal Action<string>? TagClicked { get; set; }

        /// <summary>Invoked when the <c>[+ Add]</c> button is clicked.</summary>
        internal Action? AddRequested { get; set; }

        /// <summary>Invoked with the height delta (new - previous) when a render changes the flow's height.</summary>
        internal Action<float>? HeightChanged { get; set; }

        /// <summary>The flow root's current height. The baseline on first render is the prefab height.</summary>
        internal float Height => 0f;

        /// <summary>
        /// Rebuilds rows for <paramref name="tags"/> (null == empty); raises <see cref="HeightChanged"/>
        /// when the height moved.
        /// </summary>
        internal void Render(IReadOnlyList<string>? tags)
        {
        }

        /// <summary>Gates every tag <c>Button</c> and the <c>[+ Add]</c> <c>Button</c>.</summary>
        internal void SetInteractable(bool interactable)
        {
        }

        public void Dispose()
        {
        }
    }
}
