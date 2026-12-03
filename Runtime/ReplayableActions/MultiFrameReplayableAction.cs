// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Base class of capture and replayable multi-frame actions.
    /// </summary>
    /// <remarks>
    /// The <c>FrameCount</c> and <c>UnscaledTime</c> properties set the **end time** of action.
    /// <p/>
    /// Names of implementation classes need not contain <c>Replayable</c>, e.g., <c>SwipeAction</c>.
    /// </remarks>
    public abstract class MultiFrameReplayableAction : ReplayableAction
    {
        /// <summary>
        /// Duration of the action (start to end) in seconds.
        /// </summary>
        public float Duration { get; set; }

        /// <summary>
        /// Duration of the action (start to end) in frames.
        /// </summary>
        public int DurationFrames { get; set; }
    }
}
