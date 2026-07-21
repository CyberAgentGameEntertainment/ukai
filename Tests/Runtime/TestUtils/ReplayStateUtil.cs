// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace Ukai.TestUtils
{
    public static class ReplayStateUtil
    {
        public static async UniTask WaitFor(ReplayState state, int timeout = 5000)
        {
            using var cts = new CancellationTokenSource();
            using (cts.CancelAfterSlim(timeout))
            {
                try
                {
                    while (ReplayController.Instance.State != state)
                    {
                        await UniTask.Yield(cts.Token);
                    }
                }
                catch (OperationCanceledException e)
                {
                    if (e.CancellationToken == cts.Token)
                    {
                        throw new AssertionException("Timeout waiting for state: " + state);
                    }
                }
            }
        }
    }
}
