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
    public partial struct StubActionThatThrowsException : IReplayableAction
    {
        public int FrameCount { get; set; }
        public float UnscaledTime { get; set; }
        public string Screenshot { get; set; }
        [YamlIgnore] public DelayType DelayType { get; set; }
        [YamlIgnore] public bool IgnoreClipping { get; set; }
        [YamlIgnore] public uint ReplaySequence { get; set; }
        [YamlIgnore] public string IconText { get; set; }

        public UniTask ReplayActionAsync(ReplayController controller, CancellationToken cancellationToken = default)
        {
            throw new ApplicationException("Throw exception in ReplayActionAsync");
        }
    }
}
