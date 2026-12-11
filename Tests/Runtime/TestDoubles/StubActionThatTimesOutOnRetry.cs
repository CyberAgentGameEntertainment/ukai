// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine;
using VYaml.Annotations;
using DelayType = Ukai.ReplayableActions.DelayType;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// Throws <see cref="ApplicationException"/> on the first replay, then times out finding a GameObject
    /// that does not exist on every retry.
    /// </summary>
    [YamlObject]
    public partial class StubActionThatTimesOutOnRetry : ReplayableAction
    {
        private bool _replayed;

        [YamlIgnore]
        public override DelayType DelayType => default;

        [YamlIgnore]
        public override bool IgnoreClipping => false;

        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            if (!_replayed)
            {
                _replayed = true;
                throw new ApplicationException("Throw exception in ReplayActionAsync");
            }

            await controller.Finder.FindByNameAsync("NotExistObject", reachable: false,
                cancellationToken: cancellationToken);
        }
    }
}
