// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;

namespace Ukai.Backends
{
    /// <summary>
    /// Represents a failure while communicating with an <see cref="IBackend"/> implementation.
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
