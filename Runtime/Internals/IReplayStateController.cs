// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.Internals
{
    /// <summary>
    /// Interface of <see cref="ReplayController"/> for replay state control.
    /// </summary>
    internal interface IReplayStateController
    {
        /// <summary>
        /// Current replay state.
        /// </summary>
        ReplayState State { get; }

        /// <summary>
        /// Pause the replay.
        /// </summary>
        void Pause();

        /// <summary>
        /// Resume the replay.
        /// </summary>
        void Resume();

        /// <summary>
        /// Step to the next action and pause.
        /// </summary>
        void Step();

        /// <summary>
        /// Stop the replay.
        /// </summary>
        void Stop();

        /// <summary>
        /// Skip the errored action and resume replay.
        /// </summary>
        void Skip();

        /// <summary>
        /// Retry the errored action and resume replay.
        /// </summary>
        void Retry();
    }
}
