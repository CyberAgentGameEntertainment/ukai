// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Canvas manager for Ukai UI.
    /// </summary>
    internal class UkaiCanvas
    {
        /// <summary>
        /// Root GameObject of the canvas.
        /// </summary>
        public GameObject? CanvasRoot { get; private set; }

        private static UkaiCanvas? s_instance;

        private UkaiCanvas()
        {
        }

        /// <summary>
        /// Creates or gets the singleton instance.
        /// </summary>
        /// <param name="sortingOrder">The sorting order for the canvas.</param>
        /// <returns>The singleton instance.</returns>
        public static UkaiCanvas GetInstance(int sortingOrder)
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            s_instance = new UkaiCanvas();
            s_instance.Initialize(sortingOrder);
            return s_instance;
        }

        private void Initialize(int sortingOrder)
        {
            CanvasRoot = new GameObject("UkaiCanvas");
            Object.DontDestroyOnLoad(CanvasRoot);

            var canvas = CanvasRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var canvasScaler = CanvasRoot.AddComponent<CanvasScaler>();
            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasScaler.referenceResolution = new Vector2(800, 480);
            canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            canvasScaler.matchWidthOrHeight = 1f;

            CanvasRoot.AddComponent<GraphicRaycaster>();

            var eventSystem = Object.FindAnyObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                new GameObject("EventSystem").AddComponent<EventSystem>();
            }
        }

        /// <summary>
        /// Disposes the singleton instance and destroys the root GameObject.
        /// </summary>
        public static void DisposeInstance()
        {
            if (s_instance == null)
            {
                return;
            }

            if (s_instance.CanvasRoot != null)
            {
                Object.Destroy(s_instance.CanvasRoot);
                s_instance.CanvasRoot = null;
            }

            s_instance = null;
        }
    }
}
