// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Ukai.VerifyStrategies
{
    /// <summary>
    /// Strategy that finds the verify candidates at a screen position and captures the verify action of the selected one.
    /// Register implementations in <see cref="Config.VerifyStrategies"/>.
    /// </summary>
    /// <remarks>
    /// A custom verify action must also be registered in <see cref="Config.ReplayableTypes"/>.
    /// </remarks>
    public interface IVerifyStrategy
    {
        /// <summary>
        /// Finds the verify candidates at the screen position.
        /// </summary>
        /// <param name="screenPosition">Screen position the tester clicked</param>
        /// <returns>Verify candidates; empty when there is none</returns>
        IReadOnlyList<VerifyCandidate> FindCandidates(Vector2 screenPosition);

        /// <summary>
        /// Captures the verify action of the selected verify candidate with the expected value the tester entered.
        /// Sets the frame count and the time of the action to those at the call of this method.
        /// </summary>
        /// <param name="candidate">Verify candidate this strategy returned from <see cref="FindCandidates"/></param>
        /// <param name="expected">Expected value the tester entered; initially <see cref="VerifyCandidate.Value"/></param>
        /// <param name="cancellationToken"></param>
        Awaitable CaptureAsync(VerifyCandidate candidate, string expected,
            CancellationToken cancellationToken = default);
    }
}
