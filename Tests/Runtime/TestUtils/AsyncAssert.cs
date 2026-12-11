// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Ukai.TestUtils
{
    /// <summary>
    /// Exception-catching helpers for async assertions, shared by every fixture that awaits a UniTask
    /// or an Awaitable expected to throw.
    /// </summary>
    internal static class AsyncAssert
    {
        /// <summary>
        /// Returns the <typeparamref name="TException"/> thrown by <paramref name="action"/>, or null
        /// when it completes without throwing.
        /// </summary>
        /// <remarks>
        /// NUnit's Assert.ThrowsAsync blocks the calling thread while awaiting the delegate's Task,
        /// which deadlocks under Unity's SynchronizationContext when the continuation needs to resume
        /// on that same (blocked) thread. Awaiting directly in an async Task test method avoids the
        /// blocking wait entirely.
        /// </remarks>
        internal static async Task<TException?> CatchAsync<TException>(Func<UniTask> action)
            where TException : Exception
        {
            try
            {
                await action();
            }
            catch (TException e)
            {
                return e;
            }

            return null;
        }

        /// <inheritdoc cref="CatchAsync{TException}(Func{UniTask})"/>
        internal static Task<TException?> CatchAsync<TException>(Func<Awaitable> action)
            where TException : Exception
        {
            return CatchAsync<TException>(() => action().AsUniTask());
        }
    }
}
