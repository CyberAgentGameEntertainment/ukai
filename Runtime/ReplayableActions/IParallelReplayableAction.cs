// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Ukai.ReplayableActions.Utils;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Capture and replayable parallel action interface.
    /// <p/>
    /// Parallel actions write capture data twice: once for the start phase and once for the end phase.
    /// At first, set <see cref="ParallelActionPhase"/> to <c>Start</c> in the constructor. and capture it with <see cref="CaptureController.CaptureActionAsync(IReplayableAction,bool,CancellationToken)"/> method.
    /// Once the action is complete, set <see cref="ParallelActionPhase"/> to <c>End</c> and capture it with <see cref="CaptureController.CaptureActionAsync(IReplayableAction,bool,CancellationToken)"/> method.
    /// For example, <see cref="ClickAndHoldAction"/> start in <c>OnPointerDown</c> event and end in <c>OnPointerUp</c> event.
    /// We recommend implementing the <c>EndAction</c> method to transition to the end phase.
    /// In the <c>EndAction</c> method, update the <c>FrameCount</c> and <c>UnscaledTime</c> to the current time and set the <c>Duration</c> from start to end.
    /// <p/>
    /// If the started operation is canceled, set <see cref="ParallelActionPhase"/> to <c>Cancel</c> and capture it with <see cref="CaptureController.CaptureActionAsync(IReplayableAction,bool,CancellationToken)"/> method.
    /// This is mainly used on a PC when a drag is canceled by pressing the `Esc` key or by dragging outside the window.
    /// However, if the drop occurs outside a permitted area, it would be better to be able to reproduce the drag ending at those coordinates. (The game title will cancel the operation.)
    /// We recommend implementing the <c>CancelAction</c> method to transition to the cancel phase.
    /// In the <c>CancelAction</c> method, update the <c>FrameCount</c> and <c>UnscaledTime</c> to the current time.
    /// <p/>
    /// If an error occurs within the <c>ReplayActionAsync</c> method, you can pause the replay and display exception information by calling the <see cref="ReplayController.OnError"/> method.
    /// If throwing an exception, an error will be displayed in the End phase of the action.
    /// </summary>
    public interface IParallelReplayableAction : IReplayableAction
    {
        /// <summary>
        /// An identifier for associating the start and end phases.
        /// This property must be set in the constructor.
        /// </summary>
        /// <remarks>
        /// This id is a sequential number unique within a single capture session.
        /// The order of the numbers is not significant. The only requirement is that it be unique within the YAML file and that start and end are a pair.
        /// You can use <see cref="ParallelActionHelper.GetNextActionId"/> to get a unique action ID.
        /// </remarks>
        int ActionId { get; }

        /// <summary>
        /// Parallel action phase.
        /// This property must be set to <c>Start</c> in the constructor and to <c>End</c> when capturing the end of the action.
        /// </summary>
        ParallelActionPhase ActionPhase { get; }

        /// <summary>
        /// Duration of the parallel action (start to end) in seconds.
        /// This property must be set when the end of the action.
        /// </summary>
        float Duration { get; }

        /// <summary>
        /// Marks whether the action is invalid.
        /// Invalid case: no <c>End</c> entry for a <c>Start</c> entry, or no matching <c>Start</c> entry for an <c>End</c> entry.
        /// <p/>
        /// Set in <see cref="ReplayController"/>, so it does not need to be set by the constructor or the game title.
        /// </summary>
        [YamlIgnore] // Not serialized.
        bool Invalid { get; set; }

        /// <summary>
        /// Transition to the <see cref="ParallelActionPhase.Cancel"/> phase.
        /// </summary>
        void CancelAction();

        /// <summary>
        /// Copy properties from <c>End</c> phase action to this (<c>Start</c> phase) action.
        /// This method is used in the replay process to associate the start and end phases of a parallel action.
        /// Called in <see cref="ReplayController"/>.
        /// </summary>
        /// <remarks>
        /// Do not copy <see cref="IReplayableAction.FrameCount"/> and <see cref="IReplayableAction.UnscaledTime"/>.
        /// Do not need copy <see cref="Duration"/>.
        /// </remarks>
        /// <param name="endAction"></param>
        void CopyFrom(IParallelReplayableAction endAction);
    }
}
