// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using Ukai.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.Components.EasyCapture
{
    /// <summary>
    /// Raycasts and drag threshold checks that approximate the rules of the <c>InputSystemUIInputModule</c>.
    /// </summary>
    internal static class PointerRaycast
    {
        /// <summary>
        /// Returns the GameObject of the first hit of <see cref="EventSystem.RaycastAll"/>.
        /// </summary>
        /// <param name="eventSystem">The EventSystem to raycast with.</param>
        /// <param name="screenPosition">The screen position to raycast at.</param>
        /// <param name="buffer">A work buffer; its contents after the call are unspecified.</param>
        /// <returns>The first hit, or <c>null</c> when nothing is hit or the first hit is the Ukai UI.</returns>
        public static GameObject? RaycastTopmost(EventSystem eventSystem, Vector2 screenPosition,
            List<RaycastResult> buffer)
        {
            eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = screenPosition }, buffer);
            if (buffer.Count == 0)
            {
                return null;
            }

            var topmost = buffer[0].gameObject;
            return UkaiCanvas.Contains(topmost) ? null : topmost;
        }

        /// <summary>
        /// Returns whether the pointer moved from <paramref name="pressPosition"/> by the drag threshold or more.
        /// </summary>
        /// <param name="eventSystem">The EventSystem whose <see cref="EventSystem.pixelDragThreshold"/> is used.</param>
        /// <param name="pressPosition">The screen position where the pointer was pressed.</param>
        /// <param name="currentPosition">The current screen position of the pointer.</param>
        /// <returns><c>true</c> if the distance is equal to or greater than the threshold.</returns>
        public static bool ExceedsDragThreshold(EventSystem eventSystem, Vector2 pressPosition,
            Vector2 currentPosition)
        {
            float threshold = eventSystem.pixelDragThreshold;
            return (pressPosition - currentPosition).sqrMagnitude >= threshold * threshold;
        }
    }
}
