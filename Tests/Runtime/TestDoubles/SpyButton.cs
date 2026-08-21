// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.TestDoubles
{
    [RequireComponent(typeof(Button))]
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class SpyButton : MonoBehaviour
    {
        public int ClickCount { get; private set; }
        public bool WasClicked => ClickCount > 0;
        public float LastClickTime { get; private set; }

        private void Start()
        {
            var button = GetComponent<Button>();
            button.onClick.AddListener(() =>
            {
                ClickCount++;
                LastClickTime = Time.realtimeSinceStartup;
            });
        }
    }
}
