// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Ukai.VerifyStrategies;
using UnityEngine;

namespace Ukai.TestDoubles
{
    // Returns the candidates of the given labels at every screen position, except the positions given their own
    // candidates by SetCandidatesAt. Captures nothing.
    public class StubVerifyStrategy : IVerifyStrategy
    {
        private readonly IReadOnlyList<VerifyCandidate> _candidates;
        private readonly Dictionary<Vector2, IReadOnlyList<VerifyCandidate>> _candidatesAt = new();

        public StubVerifyStrategy(params string[] labels)
        {
            _candidates = CreateCandidates(labels);
        }

        public void SetCandidatesAt(Vector2 screenPosition, params string[] labels)
        {
            _candidatesAt[screenPosition] = CreateCandidates(labels);
        }

        public virtual IReadOnlyList<VerifyCandidate> FindCandidates(Vector2 screenPosition)
        {
            return _candidatesAt.TryGetValue(screenPosition, out var candidates) ? candidates : _candidates;
        }

        // async without await: Awaitable has no completed instance to return, and an
        // AwaitableCompletionSource would allocate per call.
#pragma warning disable CS1998
        public virtual async Awaitable CaptureAsync(VerifyCandidate candidate,
            CancellationToken cancellationToken = default)
        {
        }
#pragma warning restore CS1998

        private static IReadOnlyList<VerifyCandidate> CreateCandidates(IEnumerable<string> labels)
        {
            return labels.Select(label => new VerifyCandidate(label, new DummyAction())).ToList();
        }
    }
}
