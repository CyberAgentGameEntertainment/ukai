// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// Exception thrown by the spy backends to simulate a failure while communicating with a backend.
    /// </summary>
    // RCS1194 (implement standard exception constructors) does not fit: this test double must always
    // carry a message, so a parameterless constructor would only enable meaningless failures.
#pragma warning disable RCS1194
    public sealed class BackendException : Exception
#pragma warning restore RCS1194
    {
        public BackendException(string message) : base(message)
        {
        }

        public BackendException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}
