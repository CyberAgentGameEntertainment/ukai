// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;

namespace Ukai.Exceptions
{
    /// <summary>
    /// Thrown when a verify action finds that the actual value does not equal the expected value by the timeout.
    /// </summary>
    /// <remarks>
    /// Not derived from <see cref="TimeoutException"/>: the replay auto-skips a <see cref="TimeoutException"/> of an
    /// auto-skippable action, and a failed verification must stop the replay instead.
    /// </remarks>
    public class VerifyException : Exception
    {
        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="message">Message that describes the expected and actual values</param>
        public VerifyException(string message) : base(message)
        {
        }
    }
}
