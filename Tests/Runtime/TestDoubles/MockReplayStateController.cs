// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using Ukai.Internals;

namespace Ukai.TestDoubles
{
    public class MockReplayStateController : IReplayStateController
    {
        public ReplayState State { get; set; }
        public Action? PauseDelegate { get; set; }

        public void Pause()
        {
            if (PauseDelegate == null)
            {
                throw new InvalidOperationException("PauseDelegate is not set.");
            }

            PauseDelegate.Invoke();
        }

        public void Resume() => throw new NotImplementedException();
        public void Step() => throw new NotImplementedException();
        public void Stop() => throw new NotImplementedException();
        public void Retry() => throw new NotImplementedException();
        public void Skip() => throw new NotImplementedException();
    }
}
