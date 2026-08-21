// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Ukai.ReplayableActions;

namespace Ukai
{
    /// <summary>
    /// The delay mode for the replay session.
    /// specified when starting replay.
    /// </summary>
    /// <seealso cref="DelayType"/>
    public enum DelayMode
    {
        NoDelay = 0,
        DelayByFrameCount,
        DelayByTimestamp, // Use unscaled time
    }
}
