// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using TestHelper.UI.Extensions;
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
        // The text of each candidate FindCandidates returned.
        // A weak table rather than a Dictionary cleared on each FindCandidates: an entry lives as long as its
        // candidate, so a candidate stays valid whatever is found after it.
        // Kept here rather than in VerifyCandidate: a candidate is a pair of strings the UI displays, common to
        // every strategy, and has no place for what one strategy captures from.
        private readonly ConditionalWeakTable<VerifyCandidate, GameObject> _targets = new();

        /// <inheritdoc/>
        public IReadOnlyList<VerifyCandidate> FindCandidates(Vector2 screenPosition)
        {
            // Not a raycast: it misses the texts that are not raycast targets and those behind other UI.
            var hits = new List<Hit>();
#if UNITY_6000_4_OR_NEWER
            // Unity 6000.4 drops the FindObjectsSortMode parameter.
            var uguiTexts = Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude);
            var tmpTexts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude);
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
                var candidate = new VerifyCandidate(hit.GameObject.transform.GetPath(), hit.Text);
                candidates.Add(candidate);
                _targets.Add(candidate, hit.GameObject);
            }

            return candidates;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Captures nothing and logs a warning when the text is destroyed after <see cref="FindCandidates"/>.
        /// </remarks>
        /// <exception cref="ArgumentException">
        /// The candidate is not one <see cref="FindCandidates"/> of this strategy returned.
        /// </exception>
        public async Awaitable CaptureAsync(VerifyCandidate candidate, string expected,
            CancellationToken cancellationToken = default)
        {
            if (!_targets.TryGetValue(candidate, out var target))
            {
                throw new ArgumentException("The candidate is not one FindCandidates of this strategy returned.",
                    nameof(candidate));
            }

            if (target == null)
            {
                // A warning rather than an exception: the game keeps running while the tester enters the
                // expected value, so the text disappearing is not a defect of the caller.
                Debug.LogWarning($"Verify action is not captured: GameObject ({candidate.Path}) is destroyed.");
                return;
            }

            await CaptureController.Instance.CaptureActionAsync(new VerifyTextAction(target, expected),
                cancellationToken: cancellationToken);
        }

        private static void AddIfHit(List<Hit> hits, Graphic graphic, string? text, Vector2 screenPosition)
        {
            if (!graphic.isActiveAndEnabled || UkaiCanvas.Contains(graphic.gameObject))
            {
                return;
            }

            Canvas? rootCanvas = null;
            Camera? camera;
            var siblingIndexes = Array.Empty<int>();
            var depth = 0f;

            // By component type rather than by Graphic.canvas: a TextMeshPro placed under a Canvas is still
            // drawn in 3D space.
            if (graphic is TextMeshPro)
            {
                camera = Camera.main;
                if (camera == null)
                {
                    return; // Nothing to judge the screen position from.
                }

                depth = camera.WorldToScreenPoint(graphic.transform.position).z;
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
                siblingIndexes = GetSiblingIndexes(graphic.transform);
            }

            if (RectTransformUtility.RectangleContainsScreenPoint(graphic.rectTransform, screenPosition, camera))
            {
                hits.Add(new Hit(graphic.gameObject, text ?? string.Empty, rootCanvas, siblingIndexes, depth));
            }
        }

        /// <summary>
        /// Returns the camera the <c>RectTransform</c>s on the canvas are projected by; <c>null</c> when they are
        /// in screen coordinates.
        /// </summary>
        /// <remarks>
        /// Not <c>GetAssociatedCamera</c> of test-helper.ui: it returns <c>null</c> for a World Space canvas without
        /// an event camera, which judges the canvas as if it were in screen coordinates.
        /// </remarks>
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
            if (xCanvas == null && yCanvas == null)
            {
                return x.Depth.CompareTo(y.Depth); // Both in 3D space: the nearer to the camera is in front.
            }

            // The order between a text on a Canvas and one in 3D space is undefined; those on a Canvas come first.
            if (xCanvas == null)
            {
                return 1;
            }

            if (yCanvas == null)
            {
                return -1;
            }

            var xOverlay = xCanvas.renderMode == RenderMode.ScreenSpaceOverlay;
            var yOverlay = yCanvas.renderMode == RenderMode.ScreenSpaceOverlay;
            if (xOverlay != yOverlay)
            {
                return xOverlay ? -1 : 1; // An overlay is drawn after everything a camera draws.
            }

            if (xCanvas.sortingOrder != yCanvas.sortingOrder)
            {
                return yCanvas.sortingOrder.CompareTo(xCanvas.sortingOrder);
            }

            // Canvases of the same sorting order are compared by hierarchy order too, rather than as equal:
            // equal across canvases but ordered within one is not transitive, and the sort may then misorder
            // the texts of one canvas.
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
            public readonly GameObject GameObject;
            public readonly string Text;
            public readonly Canvas? RootCanvas;   // null for a TextMeshPro in 3D space
            public readonly int[] SiblingIndexes; // from the scene root down to the text; empty in 3D space
            public readonly float Depth;          // distance from Camera.main, for a TextMeshPro in 3D space

            public Hit(GameObject gameObject, string text, Canvas? rootCanvas, int[] siblingIndexes, float depth)
            {
                GameObject = gameObject;
                Text = text;
                RootCanvas = rootCanvas;
                SiblingIndexes = siblingIndexes;
                Depth = depth;
            }
        }
    }
}
