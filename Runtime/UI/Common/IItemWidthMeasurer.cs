// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;

namespace Ukai.UI.Common
{
    /// <summary>
    /// Measures the width of a widget item (e.g. a <c>TagFlow</c> cell or a <c>ListView</c> label).
    /// Injected because font metrics differ per platform/import settings; a substituted measurer
    /// makes width-dependent layout deterministic in tests without touching production code.
    /// </summary>
    internal interface IItemWidthMeasurer
    {
        /// <summary>The preferred width to use for <paramref name="item"/> when sizing or wrapping it.</summary>
        float MeasureWidth(RectTransform item);
    }
}
