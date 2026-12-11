// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// Holds the stop flow inside its callback until the test releases it, so that the test decides what
    /// else runs while a stop is suspended before it reaches the channel lock.
    /// </summary>
    public class BlockingCaptureStopCallbacks : ICaptureStopCallbacks
    {
        private readonly UniTaskCompletionSource _gate = new UniTaskCompletionSource();

        public int CallbackOrder => 0;

        /// <summary>
        /// Lets the suspended stop continue.
        /// </summary>
        public void Release()
        {
            _gate.TrySetResult();
        }

        public async Awaitable BeforeStopAsync(int channel, CancellationToken cancellationToken)
        {
            await _gate.Task;
        }
    }
}
