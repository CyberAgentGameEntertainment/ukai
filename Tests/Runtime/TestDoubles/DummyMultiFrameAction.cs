// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine;
using DelayType = Ukai.ReplayableActions.DelayType;

namespace Ukai.TestDoubles
{
    public class DummyMultiFrameAction : MultiFrameReplayableAction
    {
        public override DelayType DelayType { get; }

        public override bool IgnoreClipping => false;

        public DummyMultiFrameAction(DelayType delayType)
        {
            DelayType = delayType;
        }

        public override Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }
    }
}
