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
        public StubParallelActionThatThrowsException()
        {
            ActionPhase = ParallelActionPhase.Start;
        }

        /// <summary>
        /// <c>"TimeoutException"</c> throws <see cref="TimeoutException"/>; any other value throws <see cref="ApplicationException"/>.
        /// </summary>
        public string? ExceptionType { get; set; }

        private Exception CreateException()
        {
            const string Message = "Throw exception in ReplayActionAsync";
            return ExceptionType == nameof(TimeoutException)
                ? new TimeoutException(Message)
                : new ApplicationException(Message);
        }

        [YamlIgnore]
        public override DelayType DelayType => default;

        [YamlIgnore]
        public override bool IgnoreClipping => false;

        public override async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            await UniTask.NextFrame();
            throw CreateException();
        }
    }
}
