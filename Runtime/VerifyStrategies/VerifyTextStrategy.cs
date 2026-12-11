// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using TMPro;
using Ukai.ReplayableActions;
using Ukai.UI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ukai.VerifyStrategies
{
    /// <summary>
    /// Verify strategy for the text of a <see cref="UnityEngine.UI.Text"/> or <see cref="TMPro.TMP_Text"/>
    /// (<see cref="TMPro.TextMeshProUGUI"/> and <see cref="TMPro.TextMeshPro"/>), captured as a <see cref="VerifyTextAction"/>.
    /// </summary>
    /// <remarks>
    /// The verify candidates are the active and enabled texts whose <c>RectTransform</c> covers the screen position,
    /// including those hidden behind other UI and those that are not raycast targets, ordered from the frontmost.
    /// A <see cref="TMPro.TextMeshPro"/> in 3D space is judged as seen from <see cref="Camera.main"/>.
    /// The order between a text on a <c>Canvas</c> and a <see cref="TMPro.TextMeshPro"/> in 3D space is undefined.
    /// </remarks>
    public sealed class VerifyTextStrategy : IVerifyStrategy
    {
        /// <inheritdoc/>
        public IReadOnlyList<VerifyCandidate> FindCandidates(Vector2 screenPosition)
        {
            // Not a raycast: it misses the texts that are not raycast targets and those behind other UI.
            var hits = new List<Hit>();
#if UNITY_6000_4_OR_NEWER
            // Unity 6000.4 drops the FindObjectsSortMode parameter.
            var uguiTexts = Object.FindObjectsByType<Text>();
            var tmpTexts = Object.FindObjectsByType<TMP_Text>();
#else
            var uguiTexts = Object.FindObjectsByType<Text>(FindObjectsSortMode.None);
            var tmpTexts = Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None);
#endif
            foreach (var text in uguiTexts)
            {
                AddIfHit(hits, text, text.text, screenPosition);
            }

            // TMP_Text is the base of both TextMeshProUGUI (on Canvas) and TextMeshPro (in 3D space).
            foreach (var text in tmpTexts)
            {
                AddIfHit(hits, text, text.text, screenPosition);
            }

            hits.Sort(CompareFrontToBack);

            var candidates = new List<VerifyCandidate>(hits.Count);
            foreach (var hit in hits)
            {
                var gameObject = hit.Graphic.gameObject;
                candidates.Add(new VerifyCandidate($"{gameObject.name}: {hit.Text}",
                    new VerifyTextAction(gameObject, hit.Text)));
            }

            return candidates;
        }

        /// <inheritdoc/>
        public async Awaitable CaptureAsync(VerifyCandidate candidate, CancellationToken cancellationToken = default)
        {
            // Overwritten rather than kept: the constructor stamped them when FindCandidates created the action.
            candidate.Action.FrameCount = Time.frameCount;
            candidate.Action.UnscaledTime = Time.unscaledTime;

            await CaptureController.Instance.CaptureActionAsync(candidate.Action, cancellationToken: cancellationToken);
        }

        private static void AddIfHit(List<Hit> hits, Graphic graphic, string? text, Vector2 screenPosition)
        {
            if (!graphic.isActiveAndEnabled || UkaiCanvas.Contains(graphic.gameObject))
            {
                return;
            }

            // By component type rather than by Graphic.canvas: a TextMeshPro placed under a Canvas is still
            // drawn in 3D space.
            var in3DSpace = graphic is TextMeshPro;
            Canvas? rootCanvas = null;
            Camera? camera;
            if (in3DSpace)
            {
                camera = Camera.main;
                if (camera == null)
                {
                    return; // Nothing to judge the screen position from.
                }
            }
            else
            {
                var canvas = graphic.canvas;
                if (canvas == null)
                {
                    return; // Not drawn.
                }

                rootCanvas = canvas.rootCanvas;
                camera = GetCanvasCamera(rootCanvas);
            }

            if (!RectTransformUtility.RectangleContainsScreenPoint(graphic.rectTransform, screenPosition, camera))
            {
                return;
            }

            var depth = in3DSpace ? camera!.WorldToScreenPoint(graphic.transform.position).z : 0f;
            hits.Add(new Hit(graphic, text ?? string.Empty, rootCanvas, GetSiblingIndexes(graphic.transform), depth));
        }

        /// <summary>
        /// Returns the camera the <c>RectTransform</c>s on the canvas are projected by; <c>null</c> when they are
        /// in screen coordinates.
        /// </summary>
        private static Camera? GetCanvasCamera(Canvas rootCanvas)
        {
            if (rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                return null;
            }

            if (rootCanvas.worldCamera != null)
            {
                return rootCanvas.worldCamera;
            }

            // A Screen Space - Camera canvas without a camera is drawn as an overlay.
            return rootCanvas.renderMode == RenderMode.WorldSpace ? Camera.main : null;
        }

        private static int[] GetSiblingIndexes(Transform transform)
        {
            var indexes = new List<int>();
            for (var current = transform; current != null; current = current.parent)
            {
                indexes.Add(current.GetSiblingIndex());
            }

            indexes.Reverse();
            return indexes.ToArray();
        }

        private static int CompareFrontToBack(Hit x, Hit y)
        {
            var xCanvas = x.RootCanvas;
            var yCanvas = y.RootCanvas;
            if (xCanvas == null || yCanvas == null)
            {
                if (xCanvas == null && yCanvas == null)
                {
                    return x.Depth.CompareTo(y.Depth); // Both in 3D space: the nearer to the camera is in front.
                }

                return xCanvas != null ? -1 : 1; // The order is undefined; texts on a Canvas come first.
            }

            if (xCanvas != yCanvas)
            {
                var xOverlay = xCanvas.renderMode == RenderMode.ScreenSpaceOverlay;
                var yOverlay = yCanvas.renderMode == RenderMode.ScreenSpaceOverlay;
                if (xOverlay != yOverlay)
                {
                    return xOverlay ? -1 : 1; // An overlay is drawn after everything a camera draws.
                }

                return yCanvas.sortingOrder.CompareTo(xCanvas.sortingOrder);
            }

            // Hierarchy order rather than Graphic.depth: the depth is -1 until the canvas renders the graphic,
            // and stays -1 while it has no geometry, e.g., an empty string.
            // Nested canvases that override sorting are not considered: they are compared by hierarchy order too.
            var length = Math.Min(x.SiblingIndexes.Length, y.SiblingIndexes.Length);
            for (var i = 0; i < length; i++)
            {
                if (x.SiblingIndexes[i] != y.SiblingIndexes[i])
                {
                    return y.SiblingIndexes[i].CompareTo(x.SiblingIndexes[i]); // The later sibling is in front.
                }
            }

            return y.SiblingIndexes.Length.CompareTo(x.SiblingIndexes.Length); // A descendant is in front.
        }

        private readonly struct Hit
        {
            public readonly Graphic Graphic;
            public readonly string Text;
            public readonly Canvas? RootCanvas; // null for a TextMeshPro in 3D space
            public readonly int[] SiblingIndexes; // from the scene root down to the text
            public readonly float Depth; // distance from Camera.main, for a TextMeshPro in 3D space

            public Hit(Graphic graphic, string text, Canvas? rootCanvas, int[] siblingIndexes, float depth)
            {
                Graphic = graphic;
                Text = text;
                RootCanvas = rootCanvas;
                SiblingIndexes = siblingIndexes;
                Depth = depth;
            }
        }
    }
}
