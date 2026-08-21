// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI.Common
{
    /// <summary>
    /// Default <see cref="IItemWidthMeasurer"/> using <see cref="LayoutUtility.GetPreferredWidth"/>,
    /// falling back to the item's <see cref="RectTransform.rect"/> width.
    /// </summary>
    internal sealed class LayoutItemWidthMeasurer : IItemWidthMeasurer
    {
        public float MeasureWidth(RectTransform item)
        {
            var preferredWidth = LayoutUtility.GetPreferredWidth(item);
            // A bare RectTransform with no layout-driving component (Text, LayoutElement, ...) reports a
            // preferred width of 0, which is not a usable measurement -- fall back to the authored rect.
            return preferredWidth > 0f ? preferredWidth : item.rect.width;
        }
    }
}
