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
            canvasScaler.referenceResolution = new Vector2(1366, 768);
            canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            canvasScaler.matchWidthOrHeight = 1f;

            // AddComponent<CanvasScaler>() already ran OnEnable() -> Handle() once, synchronously, under
            // the default ConstantPixelSize mode -- before the ScaleWithScreenSize settings above were in
            // place -- so scaleFactor was left at 1 until the next Canvas.preWillRenderCanvases. Toggling
            // enabled off/on re-runs OnDisable()/OnEnable() -> Handle() synchronously now that the real
            // settings are applied, so callers that measure layout immediately after GetInstance() see
            // the correct scaleFactor without waiting a frame.
            canvasScaler.enabled = false;
            canvasScaler.enabled = true;

            CanvasRoot.AddComponent<GraphicRaycaster>();

            var eventSystem = Object.FindAnyObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                new GameObject("EventSystem").AddComponent<EventSystem>();
            }
        }

        /// <summary>
        /// Returns whether the <paramref name="gameObject"/> is part of the Ukai UI.
        /// </summary>
        /// <param name="gameObject">The GameObject to check.</param>
        /// <returns><c>true</c> if <paramref name="gameObject"/> is the canvas root or its descendant.</returns>
        internal static bool Contains(GameObject gameObject)
        {
            var canvasRoot = s_instance?.CanvasRoot;
            // Compare with == null rather than relying on the nullable annotation: a destroyed UnityEngine.Object
            // is a non-null C# reference that only Unity's overloaded == reports as null.
            if (canvasRoot == null || gameObject == null)
            {
                return false;
            }

            return gameObject.transform.IsChildOf(canvasRoot.transform);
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
