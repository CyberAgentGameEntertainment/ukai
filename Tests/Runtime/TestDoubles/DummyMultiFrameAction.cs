// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using DelayType = Ukai.ReplayableActions.DelayType;

namespace Ukai.TestDoubles
{
    public struct DummyMultiFrameAction : IMultiFrameReplayableAction
    {
        public int FrameCount { get; set; }
        public float UnscaledTime { get; set; }
        public string? Screenshot { get; set; }
        public DelayType DelayType { get; set; }
        public bool IgnoreClipping => false;
        public uint ReplaySequence { get; set; }
        public string? IconText => null;

        public float Duration { get; set; }
        public int DurationFrames { get; set; }

        public UniTask ReplayActionAsync(ReplayController controller, CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }
    }
}
