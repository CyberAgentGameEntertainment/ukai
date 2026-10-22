// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;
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
    /// Ukai holds each action as a single instance, and identifies it by <see cref="ReplaySequence"/>.
    /// <p/>
    /// Pitfalls of an implementation:
    /// <list type="bullet">
    ///   <item>Do not mutate an instance until <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/> completes, because it serializes the instance after waiting for preceding captures.
    ///     When not awaiting it, create a new instance for the next capture, e.g., <c>CreateEndAction</c> or <see cref="ParallelReplayableAction.CreateCancelAction"/> for a <see cref="ParallelReplayableAction"/>.</item>
    ///   <item>Mutations of its own members in <see cref="ReplayActionAsync"/> carry over when the action is retried.</item>
    /// </list>
    /// <p/>
    /// When overriding <see cref="object.Equals(object)"/> with value equality, include <see cref="ReplaySequence"/>;
    /// otherwise, different actions with equal values share error details in the <see cref="ActionSequenceWindow"/>.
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
        public virtual bool IgnoreClipping => false;

        /// <summary>
        /// Sequence number in replay time.
        /// It is assigned when reading from YAML. It is used to uniquely identify actions in the <c>ActionSequenceWindow</c>.
        /// </summary>
        [YamlIgnore] // Not serialized.
        public uint ReplaySequence { get; set; }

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
        /// Replay acton.
        /// </summary>
        /// <param name="controller"><see cref="ReplayController"/> instance.</param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public abstract UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default);
    }
}
