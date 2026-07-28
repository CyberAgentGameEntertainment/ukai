// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;

namespace Ukai.UI
{
    /// <summary>
    /// Grows a dialog's body/background <c>RectTransform</c>s when content height changes mid-session
    /// (the <c>ReplayDialog</c> height-propagation idiom, extracted now that it has a second call site).
    /// </summary>
    internal sealed class DialogBodyResizer
    {
        internal DialogBodyResizer(RectTransform dialogBody, RectTransform dialogBackground)
        {
        }

        /// <summary>
        /// No-op for a ~0 delta. Otherwise bumps <paramref name="heightDelta"/> onto the dialog body's
        /// height (and its <c>LayoutElement.preferredHeight</c> if set), then force-rebuilds the
        /// background layout immediately.
        /// </summary>
        internal void Grow(float heightDelta)
        {
        }
    }
}
