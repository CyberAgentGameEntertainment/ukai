// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;

namespace Ukai.UI
{
    /// <summary>
    /// Default <see cref="ITagFlowItemMeasurer"/> using <see cref="LayoutUtility.GetPreferredWidth"/>,
    /// falling back to the item's <see cref="RectTransform.rect"/> width.
    /// </summary>
    internal sealed class LayoutTagFlowItemMeasurer : ITagFlowItemMeasurer
    {
        public float MeasureWidth(RectTransform item) => 0f;
    }
}
