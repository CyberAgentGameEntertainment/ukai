// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Parallel action phase.
    /// </summary>
    /// <seealso cref="IParallelReplayableAction"/>
    public enum ParallelActionPhase
    {
        NotInitialized = 0,
        Start,  // Start parallel action
        End,    // End or cancel parallel action
        Cancel, // Cancel action (instead of end)
    }
}
