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
    public partial class StubParallelActionThatThrowsException : ParallelReplayableAction
    {
        [YamlIgnore]
        public override DelayType DelayType => default;

        public override async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            await UniTask.NextFrame();
            throw new ApplicationException("Throw exception in ReplayActionAsync");
        }

        public override void CopyFrom(ParallelReplayableAction endAction)
        {
            // nop
        }
    }
}
