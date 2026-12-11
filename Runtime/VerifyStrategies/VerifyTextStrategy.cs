// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Threading;
using Ukai.ReplayableActions;
using UnityEngine;

namespace Ukai.VerifyStrategies
{
    /// <summary>
    /// Verify strategy for the text of a <see cref="UnityEngine.UI.Text"/> or <see cref="TMPro.TMP_Text"/>
    /// (<see cref="TMPro.TextMeshProUGUI"/> and <see cref="TMPro.TextMeshPro"/>), captured as a <see cref="VerifyTextAction"/>.
    /// </summary>
    public sealed class VerifyTextStrategy : IVerifyStrategy
    {
        /// <inheritdoc/>
        public IReadOnlyList<VerifyCandidate> FindCandidates(Vector2 screenPosition)
        {
            return null!;
        }

        /// <inheritdoc/>
        public async Awaitable CaptureAsync(VerifyCandidate candidate, CancellationToken cancellationToken = default)
        {
        }
    }
}
