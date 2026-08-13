// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using Ukai.UI.Common;
using UnityEngine;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// <see cref="IItemWidthMeasurer"/> test double returning fixed, test-controlled widths instead of
    /// real font metrics, so <c>TagFlow</c>'s row-wrapping is deterministic in tests
    /// (see the "Known Trade-offs" table in the capture-tags plan).
    /// </summary>
    internal sealed class StubTagFlowItemMeasurer : IItemWidthMeasurer
    {
        /// <summary>Width returned for an item whose <see cref="RectTransform.name"/> has no entry in <see cref="WidthsByName"/>.</summary>
        internal float DefaultWidth { get; set; } = 30f;

        /// <summary>Per-item width overrides, keyed by the item's <see cref="RectTransform.name"/>.</summary>
        internal Dictionary<string, float> WidthsByName { get; } = new();

        public float MeasureWidth(RectTransform item) =>
            WidthsByName.TryGetValue(item.name, out var width) ? width : DefaultWidth;
    }
}
