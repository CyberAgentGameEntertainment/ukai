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
    public partial class StubActionThatThrowsException : ReplayableAction
    {
        /// <inheritdoc cref="StubExceptions.Create"/>
        public string? ExceptionType { get; set; }

        [YamlIgnore]
        public override DelayType DelayType => default;

        [YamlIgnore]
        public override bool IgnoreClipping => false;

        public override Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            throw StubExceptions.Create(ExceptionType);
        }
    }
}
