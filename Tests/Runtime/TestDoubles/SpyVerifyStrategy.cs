// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Threading;
using Ukai.VerifyStrategies;
using UnityEngine;

namespace Ukai.TestDoubles
{
    // Records the screen positions and the candidates it receives. Returns candidates as StubVerifyStrategy does,
    // and captures nothing.
    public class SpyVerifyStrategy : StubVerifyStrategy
    {
        public List<Vector2> ScreenPositions { get; } = new();
        public List<VerifyCandidate> CapturedCandidates { get; } = new();

        public SpyVerifyStrategy(params string[] labels) : base(labels)
        {
        }

        public override IReadOnlyList<VerifyCandidate> FindCandidates(Vector2 screenPosition)
        {
            ScreenPositions.Add(screenPosition);
            return base.FindCandidates(screenPosition);
        }

        public override Awaitable CaptureAsync(VerifyCandidate candidate,
            CancellationToken cancellationToken = default)
        {
            CapturedCandidates.Add(candidate);
            return base.CaptureAsync(candidate, cancellationToken);
        }
    }
}
