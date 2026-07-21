// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// The delay type during replay time for <see cref="IReplayableAction"/> subtype.
    /// Only referenced when <c>DelayByFrameCount</c> or <c>DelayByTimestamp</c> is specified for <see cref="DelayMode"/> when starting replay.
    /// </summary>
    public enum DelayType
    {
        NoDelay = 0, // e.g., InitialAction, NoteAction, etc.
        DelayBeforeAction,
    }
}
