// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using UnityEngine;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Base class of capture and replayable parallel actions.
    /// <p/>
    /// Parallel actions write capture data twice: once for the start phase and once for the end phase.
    /// At first, set <see cref="ParallelActionPhase"/> to <c>Start</c> in the constructor, and capture it with <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/> method.
    /// Once the action is complete, capture the action created by <see cref="CreateEndAction"/> with <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/> method.
    /// If the end phase needs its own values, such as the drop position, override <see cref="CreateEndAction"/> to throw <see cref="System.InvalidOperationException"/>,
    /// and add an overload that takes those values and sets them on the action returned by <c>base.CreateEndAction()</c>; see <see cref="DragAction.CreateEndAction(Vector2,string)"/>.
    /// <p/>
    /// If the started operation is canceled, capture the action created by <see cref="CreateCancelAction"/> with <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/> method.
    /// This is mainly used on a PC when a drag is canceled by pressing the `Esc` key or by dragging outside the window.
    /// However, if the drop occurs outside a permitted area, it would be better to be able to reproduce the drag ending at those coordinates. (The game title will cancel the operation.)
    /// <p/>
    /// In replay time, <c>ReplayActionAsync</c> of the <c>Start</c> phase action is called.
    /// Read the end phase values from <see cref="PairedAction"/> cast to its own type; a paired entry has the same <see cref="ActionId"/>, so it is expected to be the same type.
    /// <p/>
    /// If an error occurs within the <c>ReplayActionAsync</c> method, you can pause the replay and display exception information by calling the <see cref="ReplayController.OnError"/> method.
    /// If throwing an exception, an error will be displayed in the End phase of the action.
    /// </summary>
    /// <remarks>
    /// Names of implementation classes need not contain <c>Replayable</c>, e.g., <c>DragAction</c>.
    /// </remarks>
    public abstract class ParallelReplayableAction : ReplayableAction
    {
        // Not reset when a capture stops: a capturer can still hold a Start of the stopped capture, and a reused id
        // would let its End pass as the End of an unrelated Start written in the next capture.
        private static uint s_nextActionId;

        /// <summary>
        /// An identifier for associating the start and end phases.
        /// Assigned in the constructor, so it does not need to be set by the derived class or the game title.
        /// </summary>
        /// <remarks>
        /// This id is a sequential number unique within the process.
        /// The order of the numbers is not significant. The only requirement is that it be unique within the YAML file and that start and end are a pair.
        /// </remarks>
        public uint ActionId { get; set; }

        /// <summary>
        /// Parallel action phase.
        /// This property must be set to <c>Start</c> in the constructor.
        /// <see cref="CreateEndAction"/> and <see cref="CreateCancelAction"/> set it to <c>End</c> and <c>Cancel</c>.
        /// </summary>
        public ParallelActionPhase ActionPhase { get; set; }

        /// <summary>
        /// Duration of the parallel action (start to end) in seconds.
        /// Set in <see cref="CreateEndAction"/>.
        /// </summary>
        public float Duration { get; set; }

        /// <summary>
        /// The paired action: the <c>End</c> or <c>Cancel</c> entry for a <c>Start</c> entry, and the <c>Start</c> entry for an <c>End</c> or <c>Cancel</c> entry.
        /// <c>null</c> when capturing, and when the entry has no paired entry.
        /// <p/>
        /// Set and used by <see cref="ReplayController"/> at replay time, so it does not need to be set by the constructor or the game title.
        /// </summary>
        [YamlIgnore] // Not serialized.
        public ParallelReplayableAction? PairedAction { get; set; }

        /// <summary>
        /// Assigns a new <see cref="ActionId"/>.
        /// </summary>
        /// <remarks>
        /// Deserialization also runs this constructor and consumes an id before overwriting it with the captured one;
        /// the gap does no harm because only uniqueness matters.
        /// </remarks>
        protected ParallelReplayableAction()
        {
            ActionId = s_nextActionId++;
        }

#if UNITY_INCLUDE_TESTS
        internal static void ResetActionId() => s_nextActionId = 0;
#endif

        /// <summary>
        /// Create the end action of this action, leaving this action unchanged.
        /// </summary>
        /// <remarks>
        /// Clones this action instead of transitioning it to the end phase in place,
        /// because when the capture of the start phase is not awaited, <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/>
        /// can serialize this action after it has already been overwritten with the end phase values.
        /// </remarks>
        /// <returns>A new action in the <c>End</c> phase with the same <see cref="ActionId"/> at the current frame, and <see cref="Duration"/> from this action</returns>
        public virtual ParallelReplayableAction CreateEndAction()
        {
            var endAction = (ParallelReplayableAction)MemberwiseClone();
            endAction.ActionPhase = ParallelActionPhase.End;
            endAction.Duration = Time.unscaledTime - UnscaledTime;
            endAction.FrameCount = Time.frameCount;
            endAction.UnscaledTime = Time.unscaledTime;
            return endAction;
        }

        /// <summary>
        /// Create the cancel action of this action, leaving this action unchanged.
        /// </summary>
        /// <remarks>
        /// Clones this action instead of transitioning it to the cancel phase in place,
        /// because when the capture of the start phase is not awaited, <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/>
        /// can serialize this action after it has already been overwritten with the cancel phase values.
        /// </remarks>
        /// <returns>A new action in the <c>Cancel</c> phase with the same <see cref="ActionId"/> at the current frame</returns>
        public ParallelReplayableAction CreateCancelAction()
        {
            var cancelAction = (ParallelReplayableAction)MemberwiseClone();
            cancelAction.ActionPhase = ParallelActionPhase.Cancel;
            cancelAction.FrameCount = Time.frameCount;
            cancelAction.UnscaledTime = Time.unscaledTime;
            return cancelAction;
        }
    }
}
