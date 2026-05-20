// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using VYaml.Annotations;
using DelayType = Ukai.ReplayableActions.DelayType;

namespace Ukai.TestDoubles
{
    [YamlObject(NamingConvention.LowerCamelCase)]
    public partial struct StubParallelActionThatCallsOnError : IParallelReplayableAction
    {
        public int FrameCount { get; set; }
        public float UnscaledTime { get; set; }
        public string Screenshot { get; set; }
        [YamlIgnore] public DelayType DelayType { get; set; }
        [YamlIgnore] public bool IgnoreClipping { get; set; }
        [YamlIgnore] public uint ReplaySequence { get; set; }
        [YamlIgnore] public string IconText { get; set; }

        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            await UniTask.NextFrame();
            controller.OnError(new ApplicationException("Throw exception in ReplayActionAsync"), this);
        }

        public int ActionId { get; set; }
        public ParallelActionPhase ActionPhase { get; set; }
        public float Duration { get; set; }
        [YamlIgnore] public bool Invalid { get; set; }

        public void CancelAction()
        {
            // nop
        }

        public void CopyFrom(IParallelReplayableAction endAction)
        {
            // nop
        }
    }
}
