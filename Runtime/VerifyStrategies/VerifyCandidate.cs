// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.VerifyStrategies
{
    /// <summary>
    /// Verify target found at the screen position the tester clicked, with its value at the time of the click.
    /// </summary>
    public sealed class VerifyCandidate
    {
        /// <summary>
        /// Hierarchy path of the verify target.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Value of the verify target at the time of the click; the initial value of the expected value the tester
        /// edits.
        /// </summary>
        public string Value { get; }

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="path">Hierarchy path of the verify target</param>
        /// <param name="value">Value of the verify target at the time of the click</param>
        public VerifyCandidate(string path, string value)
        {
            Path = path;
            Value = value;
        }
    }
}
