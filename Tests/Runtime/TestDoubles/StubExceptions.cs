// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;

namespace Ukai.TestDoubles
{
    internal static class StubExceptions
    {
        /// <summary>
        /// <c>"TimeoutException"</c> creates <see cref="TimeoutException"/>; any other value creates <see cref="ApplicationException"/>.
        /// </summary>
        internal static Exception Create(string? exceptionType)
        {
            const string Message = "Throw exception in ReplayActionAsync";
            return exceptionType == nameof(TimeoutException)
                ? new TimeoutException(Message)
                : new ApplicationException(Message);
        }
    }
}
