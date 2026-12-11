// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using TestHelper.UI.Extensions;
using TestHelper.UI.GameObjectMatchers;
using TMPro;
using Ukai.Exceptions;
using Ukai.Extensions;
using Ukai.ReplayableActions.Objects;
using UnityEngine;
using UnityEngine.UI;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Verify action that compares the text of a <see cref="UnityEngine.UI.Text"/> or <see cref="TMPro.TMP_Text"/>
    /// (<see cref="TMPro.TextMeshProUGUI"/> and <see cref="TMPro.TextMeshPro"/>) with the expected text during replay.
    /// </summary>
    /// <remarks>
    /// The replay waits until the text equals <see cref="Expected"/>, and throws <see cref="VerifyException"/> when it
    /// does not by <see cref="Config.TimeoutSeconds"/>, counted from the start of the replay of this action.
    /// </remarks>
    [YamlObject]
    public partial class VerifyTextAction : ReplayableAction
    {
        /// <summary>
        /// Verify target <c>GameObject</c> that has the text component.
        /// </summary>
        public IReplayableObject Target { get; set; }

        /// <summary>
        /// Expected text, including rich text tags. Compared by exact match.
        /// </summary>
        public string Expected { get; set; }

        /// <summary>
        /// Pageable or scrollable UI components (e.g., Scroll view, Carousel, Paged dialog) the <c>Target</c> is on.
        /// </summary>
        public IReplayableObject? Paginator { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override DelayType DelayType => DelayType.NoDelay;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override bool IgnoreClipping => false;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override string? IconText => Target.Name;

        /// <summary>
        /// Constructor that leaves every property at its default value.
        /// </summary>
#pragma warning disable CS8618
        [YamlConstructor]
        public VerifyTextAction()
        {
        }
#pragma warning restore CS8618

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="gameObject">Verify target <see cref="UnityEngine.GameObject"/> that has the text component</param>
        /// <param name="expected">Expected text, including rich text tags</param>
        public VerifyTextAction(GameObject gameObject, string expected)
        {
            Target = new ReplayableObject(gameObject);
            Expected = expected;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        /// <inheritdoc/>
        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            // Taken before finding, not after: finding the target and waiting for the text share one timeout.
            // Time.realtimeSinceStartup is the clock GameObjectFinder counts its timeout on.
            var deadline = Time.realtimeSinceStartup + controller.Config.TimeoutSeconds;

            var (result, _) = await controller.Config.PaginatorPool.FindWithPaginatorAsync(Paginator,
                controller.Finder, new TextMatcher(Target.Name, Target.Path), reachable: false, interactable: false,
                cancellationToken: cancellationToken);
            var target = result.GameObject;

            string? actual;
            while (!TryGetText(target, out actual) || actual != Expected)
            {
                // Checked after comparing, not before: a target found right at the deadline is still compared once.
                if (Time.realtimeSinceStartup >= deadline)
                {
                    throw new VerifyException(
                        $"Text of GameObject ({Target.Path}) mismatch: expected \"{Expected}\", but was \"{actual}\".");
                }

                await Awaitable.NextFrameAsync(cancellationToken);
            }
        }

        private static bool TryGetText(GameObject gameObject, out string? text)
        {
            // A target destroyed while waiting has no text; the comparison keeps failing until the deadline.
            if (gameObject == null)
            {
                text = null;
                return false;
            }

            if (gameObject.TryGetComponent<Text>(out var uguiText))
            {
                text = uguiText.text;
                return true;
            }

            // TMP_Text is the base of both TextMeshProUGUI (on Canvas) and TextMeshPro (in 3D space).
            if (gameObject.TryGetComponent<TMP_Text>(out var tmpText))
            {
                text = tmpText.text;
                return true;
            }

            text = null;
            return false;
        }

        /// <summary>
        /// Matches a <c>GameObject</c> that has a text component, by name and path.
        /// </summary>
        /// <remarks>
        /// Not <see cref="ComponentMatcher"/>: it takes one component type, and <c>Text</c> and <c>TMP_Text</c> share
        /// no base type that excludes other graphics such as <c>Image</c>.
        /// </remarks>
        private sealed class TextMatcher : IGameObjectMatcher
        {
            private readonly string? _name;
            private readonly string? _path;

            public TextMatcher(string? name, string? path)
            {
                _name = name;
                _path = path;
            }

            // The nearest common base type of Text and TMP_Text; narrows the candidates the finder collects.
            public Type ComponentType => typeof(MaskableGraphic);

            public bool IsMatch(GameObject gameObject)
            {
                return (_name == null || gameObject.name == _name) &&
                       (_path == null || gameObject.transform.MatchPath(_path)) &&
                       TryGetText(gameObject, out _);
            }

            public override string ToString() => $"type=Text or TMP_Text, name={_name}, path={_path}";
        }
    }
}
