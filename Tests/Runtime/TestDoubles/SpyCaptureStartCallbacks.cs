// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;

namespace Ukai.TestDoubles
{
    public class SpyCaptureCallbacks : ICaptureStartCallbacks, ICaptureStopCallbacks
    {
        public bool WasAfterStartAsyncCalled { get; private set; }
        public bool WasBeforeStopAsyncCalled { get; private set; }

        public int CallbackOrder => 0;

        public UniTask AfterStartAsync(int channel, CancellationToken cancellationToken)
        {
            WasAfterStartAsyncCalled = true;
            return UniTask.CompletedTask;
        }

        public UniTask BeforeStopAsync(int channel, CancellationToken cancellationToken)
        {
            WasBeforeStopAsyncCalled = true;
            return UniTask.CompletedTask;
        }
    }
}
