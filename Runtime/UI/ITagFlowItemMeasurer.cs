// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;

namespace Ukai.UI
{
    /// <summary>
    /// Measures the width of a <see cref="TagFlow"/> item for row-wrapping. Injected because font
    /// metrics differ per platform/import settings; a substituted measurer makes row-breaking
    /// deterministic in tests without touching production code.
    /// </summary>
    internal interface ITagFlowItemMeasurer
    {
        /// <summary>The width to use for <paramref name="item"/> when assigning it to a row.</summary>
        float MeasureWidth(RectTransform item);
    }
}
