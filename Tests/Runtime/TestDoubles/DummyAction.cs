// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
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

        [YamlIgnore]
        public override bool AlwaysFullSizeScreenshot { get; }

        [YamlConstructor]
        public DummyAction()
        {
        }

        public DummyAction(DelayType delayType = DelayType.NoDelay, string? iconText = null,
            bool alwaysFullSizeScreenshot = false)
        {
            DelayType = delayType;
            IconText = iconText;
            AlwaysFullSizeScreenshot = alwaysFullSizeScreenshot;
        }

        public override Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }
    }
}
