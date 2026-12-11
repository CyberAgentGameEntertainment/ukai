// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Ukai.ReplayableActions;

namespace Ukai.VerifyStrategies
{
    /// <summary>
    /// Verify action that can be captured for the screen position the tester clicked.
    /// </summary>
    public sealed class VerifyCandidate
    {
        /// <summary>
        /// Label displayed in the list of verify candidates.
        /// </summary>
        public string Label { get; }

        /// <summary>
        /// Verify action to capture when this candidate is selected.
        /// </summary>
        public ReplayableAction Action { get; }

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="label">Label displayed in the list of verify candidates</param>
        /// <param name="action">Verify action to capture when this candidate is selected</param>
        public VerifyCandidate(string label, ReplayableAction action)
        {
            Label = label;
            Action = action;
        }
    }
}
