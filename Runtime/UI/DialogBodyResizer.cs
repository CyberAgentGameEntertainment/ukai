// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Grows a dialog's body/background <c>RectTransform</c>s when content height changes mid-session
    /// (the <c>ReplayDialog</c> height-propagation idiom, extracted now that it has a second call site).
    /// </summary>
    internal sealed class DialogBodyResizer
    {
        private const float Epsilon = 0.0001f;

        private readonly RectTransform _dialogBody;
        private readonly RectTransform _dialogBackground;
        private readonly LayoutElement? _bodyLayoutElement;

        internal DialogBodyResizer(RectTransform dialogBody, RectTransform dialogBackground)
        {
            _dialogBody = dialogBody;
            _dialogBackground = dialogBackground;
            _bodyLayoutElement = dialogBody.GetComponent<LayoutElement>();
        }

        /// <summary>
        /// No-op for a ~0 delta. Otherwise bumps <paramref name="heightDelta"/> onto the dialog body's
        /// height (and its <c>LayoutElement.preferredHeight</c> if set), then force-rebuilds the
        /// background layout immediately.
        /// </summary>
        internal void Grow(float heightDelta)
        {
            if (Mathf.Abs(heightDelta) <= Epsilon)
            {
                return;
            }

            var bodySize = _dialogBody.sizeDelta;
            _dialogBody.sizeDelta = new Vector2(bodySize.x, bodySize.y + heightDelta);

            if (_bodyLayoutElement != null && _bodyLayoutElement.preferredHeight >= 0f)
            {
                _bodyLayoutElement.preferredHeight += heightDelta;
            }

            // Tag add/remove happens mid-session (unlike ReplayDialog's ctor-time sizeDelta write, which
            // predates the first layout pass), so a synchronous rebuild is required -- otherwise the
            // resize lands a frame later and an immediate geometry read (e.g. IsWithin assertions) sees
            // the stale size.
            LayoutRebuilder.ForceRebuildLayoutImmediate(_dialogBackground);
        }
    }
}
