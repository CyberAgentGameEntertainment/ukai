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
    /// Capture and replayable action interface.
    /// All replayable actions must implement this.
    /// </summary>
    /// <remarks>
    /// Use <see cref="IMultiFrameReplayableAction"/> for multi-frame actions.
    /// Use <see cref="IParallelReplayableAction"/> for parallel actions.
    /// <p/>
    /// Implementations can be either a struct or a class.
    /// Ukai holds each action as a single <see cref="IReplayableAction"/> instance (a boxed copy for a struct),
    /// mutates it only through this interface, and identifies it by <see cref="ReplaySequence"/>.
    /// <p/>
    /// Pitfalls of a struct implementation:
    /// <list type="bullet">
    ///   <item>Passing an action to <see cref="CaptureController.CaptureActionAsync(IReplayableAction,bool,CancellationToken)"/> boxes a copy, so the caller's variable does not get the <see cref="Screenshot"/> set by the method.</item>
    ///   <item>An <c>async</c> <see cref="ReplayActionAsync"/> runs on a copy of <c>this</c>, so mutations of its own members there are lost.
    ///     For a parallel action, the mutated <c>this</c> passed to <see cref="ReplayController.OnError(System.Exception,IParallelReplayableAction)"/> no longer equals the action, so its error details disappear when its icon is selected again.</item>
    ///   <item>Casting out of the interface (e.g., <c>action is MyStructAction myAction</c>) yields a copy, so mutating it does not affect the original.</item>
    /// </list>
    /// <p/>
    /// Pitfalls of a class implementation:
    /// <list type="bullet">
    ///   <item>Do not mutate an instance until <see cref="CaptureController.CaptureActionAsync(IReplayableAction,bool,CancellationToken)"/> completes, because it serializes the instance after waiting for preceding captures.
    ///     When not awaiting it, create a new instance for the next capture, e.g., for the <c>End</c> phase of an <see cref="IParallelReplayableAction"/>.</item>
    ///   <item>Mutations of its own members in <see cref="ReplayActionAsync"/> carry over when the action is retried.</item>
    /// </list>
    /// <p/>
    /// When overriding <see cref="object.Equals(object)"/> with value equality, include <see cref="ReplaySequence"/>;
    /// otherwise, different actions with equal values share error details in the <see cref="ActionSequenceWindow"/>.
    /// </remarks>
    public interface IReplayableAction
    {
        /// <summary>
        /// The frame count on which the action occurred.
        /// Set <see cref="Time.frameCount"/> in the constructor.
        /// </summary>
        /// <remarks>
        /// For <see cref="IMultiFrameReplayableAction"/> (not parallel actions), this is the action's end frame.
        /// Also, for the <c>End</c> phase of <see cref="IParallelReplayableAction"/>, this is the action's end frame.
        /// </remarks>
        int FrameCount { get; }

        /// <summary>
        /// The time on which the action occurred.
        /// Set <see cref="Time.unscaledTime"/> in the constructor.
        /// </summary>
        /// <remarks>
        /// For <see cref="IMultiFrameReplayableAction"/> (not parallel actions), this is the action's end time.
        /// Also, for the <c>End</c> phase of <see cref="IParallelReplayableAction"/>, this is the action's end time.
        /// </remarks>
        float UnscaledTime { get; }

        /// <summary>
        /// The path to the screenshot file.
        /// Relative path from the <see cref="Config.ScreenshotDirectory"/>.
        /// Set in <see cref="CaptureController.CaptureActionAsync(IReplayableAction,bool,CancellationToken)"/> method, so it does not need to be set by the constructor or the game title.
        /// </summary>
        /// <remarks>
        /// Requires a public setter for VYaml source-generated deserialization.
        /// </remarks>
        string? Screenshot { get; set; }

        /// <summary>
        /// The DelayType for each subtype.
        /// This property is not serialized. Returns a specific value for each subtype.
        /// </summary>
        [YamlIgnore] // Not serialized.
        DelayType DelayType { get; }

        /// <summary>
        /// If set to <c>true</c>, it will not be truncated when capture data is clipped, but will remain.
        /// Example of an action to set to <c>true</c>: <see cref="InitializeAction"/>.
        /// </summary>
        [YamlIgnore] // Not serialized.
        bool IgnoreClipping { get; }

        /// <summary>
        /// Sequence number in replay time.
        /// It is assigned when reading from YAML. It is used to uniquely identify actions in the <c>ActionSequenceWindow</c>.
        /// </summary>
        [YamlIgnore] // Not serialized.
        uint ReplaySequence { get; set; }

        /// <summary>
        /// Returns the text label of the icon to display in the <see cref="ActionSequenceWindow"/>.
        /// If omitted, the name of the action implementation class or structure is used.
        /// </summary>
        /// <remarks>
        /// Also used as a secondary key when using a custom icon.
        /// The primary key is the name of the action implementation class or structure.
        /// </remarks>
        /// <returns>e.g., Name of operation target <c>GameObject</c>.</returns>
        [YamlIgnore] // Not serialized.
        string? IconText { get; }

        /// <summary>
        /// Replay acton.
        /// </summary>
        /// <param name="controller"><see cref="ReplayController"/> instance.</param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        UniTask ReplayActionAsync(ReplayController controller, CancellationToken cancellationToken = default);
    }
}
