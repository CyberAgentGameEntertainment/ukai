// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine;
using VYaml.Annotations;
using DelayType = Ukai.ReplayableActions.DelayType;

namespace Ukai.TestDoubles
{
    [YamlObject]
    public partial class StubParallelActionThatCallsOnError : ParallelReplayableAction
    {
        /// <inheritdoc cref="StubExceptions.Create"/>
        public string? ExceptionType { get; set; }

        [YamlIgnore]
        public override DelayType DelayType => default;

        [YamlIgnore]
        public override bool IgnoreClipping => false;

        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            await UniTask.NextFrame();
            controller.OnError(StubExceptions.Create(ExceptionType), this);
        }
    }
}
