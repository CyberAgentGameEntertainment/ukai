// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Capture and replayable multi-frame action interface.
    /// </summary>
    /// <remarks>
    /// The <c>FrameCount</c> and <c>UnscaledTime</c> properties set the **end time** of action.
    /// </remarks>
    public interface IMultiFrameReplayableAction : IReplayableAction
    {
        /// <summary>
        /// Duration of the action (start to end) in seconds.
        /// </summary>
        float Duration { get; }

        /// <summary>
        /// Duration of the action (start to end) in frames.
        /// </summary>
        int DurationFrames { get; }
    }
}
