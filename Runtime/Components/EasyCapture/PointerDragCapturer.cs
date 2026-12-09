// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.Components.EasyCapture
{
    /// <summary>
    /// Captures pointer (mouse, pen, and touch) drags of any object with an <see cref="IDragHandler"/> as
    /// <see cref="DragAction"/>s.
    /// Place one in a scene; it reads the actions of the <c>InputSystemUIInputModule</c> before the EventSystem
    /// updates, so it neither intercepts nor changes the game's events.
    /// </summary>
    [AddComponentMenu("Ukai/Pointer Drag Capturer")]
    // Not -1000: EventSystem's own execution order is -1000, and scripts of the same order run in no
    // guaranteed order, so the EventSystem could deliver the drag before this captures it.
    [DefaultExecutionOrder(-1001)]
    public sealed class PointerDragCapturer : MonoBehaviour
    {
        private void Awake()
        {
        }

        private void Update()
        {
        }

        private void OnDisable()
        {
        }
    }
}
