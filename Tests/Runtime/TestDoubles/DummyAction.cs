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
    [YamlObject]
    public partial class DummyAction : ReplayableAction
    {
        [YamlIgnore]
        public override DelayType DelayType { get; }

        [YamlIgnore]
        public override bool IgnoreClipping => false;

        [YamlIgnore]
        public override string? IconText { get; }

        [YamlConstructor]
        public DummyAction()
        {
        }

        public DummyAction(DelayType delayType = DelayType.NoDelay, string? iconText = null)
        {
            DelayType = delayType;
            IconText = iconText;
        }

        public override Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }
    }
}
