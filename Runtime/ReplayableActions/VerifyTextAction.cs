// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Ukai.Exceptions;
using Ukai.ReplayableActions.Objects;
using UnityEngine;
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

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="gameObject">Verify target <see cref="UnityEngine.GameObject"/> that has the text component</param>
        /// <param name="expected">Expected text, including rich text tags</param>
        public VerifyTextAction(GameObject gameObject, string expected)
        {
        }
#pragma warning restore CS8618

        // async without await: Awaitable has no completed instance to return, and an
        // AwaitableCompletionSource would allocate per call.
#pragma warning disable CS1998
        /// <inheritdoc/>
        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
        }
#pragma warning restore CS1998
    }
}
