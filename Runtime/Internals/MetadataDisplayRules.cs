// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;

namespace Ukai.Internals
{
    /// <summary>
    /// Pure formatting rules for rendering <see cref="Ukai.Datastore.Metadata"/> fields in dialogs.
    /// </summary>
    internal static class MetadataDisplayRules
    {
        /// <summary>
        /// Formats <paramref name="captureDateTime"/> for display, or an empty string when it is
        /// <c>default(DateTime)</c> (i.e. no metadata file existed for the capture).
        /// </summary>
        internal static string FormatCaptureDateTime(DateTime captureDateTime)
        {
            return null!;
        }
    }
}
