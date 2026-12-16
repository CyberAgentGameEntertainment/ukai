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
    // Records the screen positions, and the candidates with the expected values, it receives. Returns candidates as
    // StubVerifyStrategy does, and captures nothing.
    public class SpyVerifyStrategy : StubVerifyStrategy
    {
        public List<Vector2> ScreenPositions { get; } = new();
        public List<(VerifyCandidate Candidate, string Expected)> Captures { get; } = new();

        public SpyVerifyStrategy(params VerifyCandidate[] candidates) : base(candidates)
        {
        }

        public override IReadOnlyList<VerifyCandidate> FindCandidates(Vector2 screenPosition)
        {
            ScreenPositions.Add(screenPosition);
            return base.FindCandidates(screenPosition);
        }

        public override Awaitable CaptureAsync(VerifyCandidate candidate, string expected,
            CancellationToken cancellationToken = default)
        {
            Captures.Add((candidate, expected));
            return base.CaptureAsync(candidate, expected, cancellationToken);
        }
    }
}
