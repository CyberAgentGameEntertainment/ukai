// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

namespace Ukai
{
    /// <summary>
    /// <see cref="ReplayController"/> state.
    /// </summary>
    /// <remarks>
    /// State transition diagram:
    /// <code>
    /// stateDiagram-v2
    ///     [*] --> Stopped
    ///     Stopped --> Replaying : Start
    ///     Replaying --> Paused : Pause
    ///     Replaying --> Lingering : Completed
    ///     Lingering --> Stopped : Dismiss
    ///     Stopped --> [*]
    ///     Paused --> Stopped : Stop
    ///     Paused --> Replaying : Resume
    ///     Paused --> Stepping : Step
    ///     Stepping --> Paused : StepCompleted
    ///     Stepping --> PausedOnError : OnError
    ///     Replaying --> PausedOnError : OnError
    ///     PausedOnError --> Replaying : Skip
    ///     PausedOnError --> Stopped : Stop
    ///     PausedOnError --> Retrying : Retry
    ///     Retrying --> PausedOnError : OnError
    ///     Retrying --> Replaying : RetryCompleted
    /// </code>
    /// Note: When an error occurs in a parallel action, the state transitions to <c>Paused</c> (not <c>PausedOnError</c>) regardless of the current state.
    /// </remarks>
    public enum ReplayState
    {
        Stopped = 0,   // not replaying
        Replaying,     // normal replaying
        Paused,        // paused. next: stop to `stopped`, resume to `Replaying`, or step to `stepping`
        Stepping,      // replay one action and pause. after that, next: `Paused`
        PausedOnError, // paused on error occurred. next: stop to `stopped`, retry to `Retrying`, or skip to `Replaying`
        Retrying,      // retry errored action. after that, next: `Replaying`
        Lingering,     // after finishing all actions or exception occurred. after that, next: `Stopped`
    }
}
