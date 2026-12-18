// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Ukai.UI;
using UnityEngine;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Base class of capture and replayable actions.
    /// All replayable actions must derive from this.
    /// </summary>
    /// <remarks>
    /// Derive from <see cref="MultiFrameReplayableAction"/> for multi-frame actions.
    /// Derive from <see cref="ParallelReplayableAction"/> for parallel actions.
    /// <p/>
    /// Names of implementation classes need not contain <c>Replayable</c>, e.g., <c>ClickAction</c>.
    /// <p/>
    /// Pitfalls:
    /// <list type="bullet">
    ///   <item>Do not mutate an instance until <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/> completes, because it serializes the instance after waiting for preceding captures.
    ///     When not awaiting it, create a new instance for the next capture, e.g., <see cref="ParallelReplayableAction.CreateEndAction"/> or <see cref="ParallelReplayableAction.CreateCancelAction"/> for a <see cref="ParallelReplayableAction"/>.</item>
    ///   <item>Mutations of its own members in <see cref="ReplayActionAsync"/> carry over when the action is retried.</item>
    /// </list>
    /// </remarks>
    public abstract class ReplayableAction
    {
        /// <summary>
        /// The frame count on which the action occurred.
        /// Set <see cref="Time.frameCount"/> in the constructor.
        /// </summary>
        /// <remarks>
        /// For <see cref="MultiFrameReplayableAction"/> (not parallel actions), this is the action's end frame.
        /// Also, for the <c>End</c> phase of <see cref="ParallelReplayableAction"/>, this is the action's end frame.
        /// </remarks>
        public int FrameCount { get; set; }

        /// <summary>
        /// The time on which the action occurred.
        /// Set <see cref="Time.unscaledTime"/> in the constructor.
        /// </summary>
        /// <remarks>
        /// For <see cref="MultiFrameReplayableAction"/> (not parallel actions), this is the action's end time.
        /// Also, for the <c>End</c> phase of <see cref="ParallelReplayableAction"/>, this is the action's end time.
        /// </remarks>
        public float UnscaledTime { get; set; }

        /// <summary>
        /// The path to the screenshot file.
        /// Relative path from the <see cref="Config.ScreenshotDirectory"/>.
        /// Set in <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/> method, so it does not need to be set by the constructor or the game title.
        /// </summary>
        public string? Screenshot { get; set; }

        /// <summary>
        /// If <c>true</c>, the replay skips this action and continues when its operation target is not found or cannot be operated.
        /// Set by the game title at capture time, e.g., for a button that may disappear before it is clicked.
        /// </summary>
        public bool AutoSkippable { get; set; }

        /// <summary>
        /// The DelayType for each subtype.
        /// This property is not serialized. Returns a specific value for each subtype.
        /// </summary>
        [YamlIgnore] // Not serialized.
        public abstract DelayType DelayType { get; }

        /// <summary>
        /// If set to <c>true</c>, it will not be truncated when capture data is clipped, but will remain.
        /// Example of an action to set to <c>true</c>: <see cref="InitializeAction"/>.
        /// </summary>
        [YamlIgnore] // Not serialized.
        public abstract bool IgnoreClipping { get; }

        /// <summary>
        /// Returns the text label of the icon to display in the <see cref="ActionSequenceWindow"/>.
        /// If <c>null</c>, the name of the action implementation class is used.
        /// </summary>
        /// <remarks>
        /// Also used as a secondary key when using a custom icon.
        /// The primary key is the name of the action implementation class.
        /// </remarks>
        /// <returns>e.g., Name of operation target <c>GameObject</c>.</returns>
        [YamlIgnore] // Not serialized.
        public virtual string? IconText => null;

        /// <summary>
        /// If <c>true</c>, the screenshot of this action is saved at full size regardless of <see cref="Config.ScreenshotScalePercent"/>.
        /// This property is not serialized. Returns a specific value for each subtype.
        /// </summary>
        [YamlIgnore] // Not serialized.
        public virtual bool AlwaysFullSizeScreenshot => false;

        /// <summary>
        /// Replay acton.
        /// </summary>
        /// <param name="controller"><see cref="ReplayController"/> instance.</param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public abstract Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default);
    }
}
