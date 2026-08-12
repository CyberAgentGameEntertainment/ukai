// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Globalization;

namespace Ukai.Internals
{
    /// <summary>
    /// Pure formatting rules for rendering <see cref="Ukai.Datastore.Metadata"/> fields in dialogs.
    /// </summary>
    internal static class MetadataDisplayRules
    {
        private const string DisplayFormat = "yyyy-MM-dd HH:mm:ss";

        /// <summary>
        /// Formats <paramref name="captureDateTime"/> for display, or an empty string when it is
        /// <c>default(DateTime)</c> (i.e. no metadata file existed for the capture).
        /// </summary>
        internal static string FormatCaptureDateTime(DateTime captureDateTime)
        {
            if (captureDateTime == default)
            {
                return string.Empty;
            }

            // InvariantCulture: forces the Gregorian calendar regardless of the thread's current
            // culture (e.g. th-TH defaults to the Buddhist calendar, which would shift the year).
            return captureDateTime.ToString(DisplayFormat, CultureInfo.InvariantCulture);
        }
    }
}
