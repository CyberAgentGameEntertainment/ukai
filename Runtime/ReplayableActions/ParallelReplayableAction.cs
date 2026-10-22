// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Ukai.ReplayableActions.Utils;
using UnityEngine;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Base class of capture and replayable parallel actions.
    /// <p/>
    /// Parallel actions write capture data twice: once for the start phase and once for the end phase.
    /// At first, set <see cref="ParallelActionPhase"/> to <c>Start</c> in the constructor. and capture it with <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/> method.
    /// Once the action is complete, create a new action in the <c>End</c> phase and capture it with <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/> method.
    /// For example, <see cref="DragAction"/> start in <c>OnBeginDrag</c> event and end in <c>OnEndDrag</c> event.
    /// We recommend implementing the <c>CreateEndAction</c> method that clones this action and transitions it to the end phase.
    /// In the end phase action, update the <c>FrameCount</c> and <c>UnscaledTime</c> to the current time and set the <c>Duration</c> from start to end.
    /// <p/>
    /// If the started operation is canceled, capture the action created by <see cref="CreateCancelAction"/> with <see cref="CaptureController.CaptureActionAsync(ReplayableAction,bool,CancellationToken)"/> method.
    /// This is mainly used on a PC when a drag is canceled by pressing the `Esc` key or by dragging outside the window.
    /// However, if the drop occurs outside a permitted area, it would be better to be able to reproduce the drag ending at those coordinates. (The game title will cancel the operation.)
    /// <p/>
    /// In replay time, <c>ReplayActionAsync</c> of the <c>Start</c> phase action is called.
    /// Read the end phase values from <see cref="PairedAction"/> cast to its own type; the pairing guarantees the same type.
    /// <p/>
    /// If an error occurs within the <c>ReplayActionAsync</c> method, you can pause the replay and display exception information by calling the <see cref="ReplayController.OnError"/> method.
    /// If throwing an exception, an error will be displayed in the End phase of the action.
    /// </summary>
    public abstract class ParallelReplayableAction : ReplayableAction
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
        public int ActionId { get; set; }

        /// <summary>
        /// Parallel action phase.
        /// This property must be set to <c>Start</c> in the constructor and to <c>End</c> when capturing the end of the action.
        /// </summary>
        public ParallelActionPhase ActionPhase { get; set; }

        /// <summary>
        /// Duration of the parallel action (start to end) in seconds.
        /// This property must be set when the end of the action.
        /// </summary>
        public float Duration { get; set; }

        /// <summary>
        /// The paired action: the <c>End</c> or <c>Cancel</c> entry for a <c>Start</c> entry, and the <c>Start</c> entry for an <c>End</c> or <c>Cancel</c> entry.
        /// <c>null</c> when capturing, and when the entry has no paired entry.
        /// <p/>
        /// Set when reading capture data for replay, so it does not need to be set by the constructor or the game title.
        /// </summary>
        [YamlIgnore] // Not serialized.
        public ParallelReplayableAction? PairedAction { get; set; }

        /// <summary>
        /// Marks whether the action is invalid.
        /// </summary>
        [YamlIgnore] // Not serialized.
        public bool Invalid { get; set; }

        /// <summary>
        /// Create the cancel action of this action, leaving this action unchanged.
        /// </summary>
        /// <returns>A new action in the <c>Cancel</c> phase with the same <see cref="ActionId"/> at the current frame</returns>
        public ParallelReplayableAction CreateCancelAction()
        {
            return null!;
        }

        /// <summary>
        /// Transition to the <see cref="ParallelActionPhase.Cancel"/> phase.
        /// </summary>
        public virtual void CancelAction()
        {
            ActionPhase = ParallelActionPhase.Cancel;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
        }

        /// <summary>
        /// Copy properties from <c>End</c> phase action to this (<c>Start</c> phase) action.
        /// </summary>
        /// <param name="endAction"></param>
        public abstract void CopyFrom(ParallelReplayableAction endAction);
    }
}
