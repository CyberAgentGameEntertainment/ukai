// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using UnityEngine;

namespace Ukai.TestDoubles
{
    public class SpyCaptureCallbacks : ICaptureStartCallbacks, ICaptureStopCallbacks
    {
        public bool WasAfterStartAsyncCalled { get; private set; }
        public bool WasBeforeStopAsyncCalled { get; private set; }

        public int CallbackOrder => 0;

        // async without await: Awaitable has no completed instance to return, and an
        // AwaitableCompletionSource would allocate per call.
#pragma warning disable CS1998
        public async Awaitable AfterStartAsync(int channel, CancellationToken cancellationToken)
        {
            WasAfterStartAsyncCalled = true;
        }

        public async Awaitable BeforeStopAsync(int channel, CancellationToken cancellationToken)
        {
            WasBeforeStopAsyncCalled = true;
        }
#pragma warning restore CS1998
    }
}
