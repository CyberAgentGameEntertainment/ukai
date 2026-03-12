// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using Ukai.Internals;

namespace Ukai.TestDoubles
{
    public class MockReplayStateController : IReplayStateController
    {
        public ReplayState State { get; set; }
        public Action PauseDelegate { get; set; }
        public Action ResumeDelegate { get; set; }
        public Action StepDelegate { get; set; }
        public Action StopDelegate { get; set; }
        public Action RetryDelegate { get; set; }
        public Action SkipDelegate { get; set; }

        public void Pause()
        {
            if (PauseDelegate == null)
            {
                throw new InvalidOperationException("PauseDelegate is not set.");
            }

            PauseDelegate.Invoke();
        }

        public void Resume()
        {
            if (ResumeDelegate == null)
            {
                throw new InvalidOperationException("ResumeDelegate is not set.");
            }

            ResumeDelegate.Invoke();
        }

        public void Step()
        {
            if (StepDelegate == null)
            {
                throw new InvalidOperationException("StepDelegate is not set.");
            }

            StepDelegate.Invoke();
        }

        public void Stop()
        {
            if (StopDelegate == null)
            {
                throw new InvalidOperationException("StopDelegate is not set.");
            }

            StopDelegate.Invoke();
        }

        public void Retry()
        {
            if (RetryDelegate == null)
            {
                throw new InvalidOperationException("RetryDelegate is not set.");
            }

            RetryDelegate.Invoke();
        }

        public void Skip()
        {
            if (SkipDelegate == null)
            {
                throw new InvalidOperationException("SkipDelegate is not set.");
            }

            SkipDelegate.Invoke();
        }
    }
}
