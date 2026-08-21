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
    public sealed class BackendException : Exception
    {
        public BackendException(string message) : base(message)
        {
        }

        public BackendException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}
