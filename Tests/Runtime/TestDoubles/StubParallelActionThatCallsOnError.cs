// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using VYaml.Annotations;
using DelayType = Ukai.ReplayableActions.DelayType;

namespace Ukai.TestDoubles
{
    [YamlObject]
    public partial class StubParallelActionThatCallsOnError : ParallelReplayableAction
    {
        [YamlIgnore]
        public override DelayType DelayType => default;

        [YamlIgnore]
        public override bool IgnoreClipping => false;

        public override async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            await UniTask.NextFrame();
            controller.OnError(new ApplicationException("Throw exception in ReplayActionAsync"), this);
        }
    }
}
