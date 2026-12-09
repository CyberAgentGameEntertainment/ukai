// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;

namespace Ukai.Components.EasyCapture
{
    /// <summary>
    /// Captures pointer (mouse, pen, and touch) clicks on any object with an
    /// <see cref="UnityEngine.EventSystems.IPointerClickHandler"/> as <see cref="ReplayableActions.ClickAction"/>s.
    /// Place one in a scene; it reads the actions of the <c>InputSystemUIInputModule</c> before the EventSystem
    /// updates, so it neither intercepts nor changes the game's events.
    /// </summary>
    [AddComponentMenu("Ukai/Pointer Click Capturer")]
    [DefaultExecutionOrder(-1000)]
    public sealed class PointerClickCapturer : MonoBehaviour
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
