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
    /// <summary>
    /// An action whose <see cref="ReplayableAction.AlwaysFullSizeScreenshot"/> is given by the test,
    /// as a game title's own action type would return it.
    /// </summary>
    [YamlObject]
    public partial class StubAlwaysFullSizeScreenshotAction : ReplayableAction
    {
        [YamlIgnore]
        public override DelayType DelayType => DelayType.NoDelay;

        [YamlIgnore]
        public override bool IgnoreClipping => false;

        [YamlIgnore]
        public override bool AlwaysFullSizeScreenshot { get; }

        [YamlConstructor]
        public StubAlwaysFullSizeScreenshotAction()
        {
        }

        public StubAlwaysFullSizeScreenshotAction(bool alwaysFullSizeScreenshot)
        {
            AlwaysFullSizeScreenshot = alwaysFullSizeScreenshot;
        }

        public override Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }
    }
}
