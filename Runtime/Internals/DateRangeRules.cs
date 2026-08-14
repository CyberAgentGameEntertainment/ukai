// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;

namespace Ukai.Internals
{
    /// <summary>
    /// Pure rules for the yyyy/MM/dd date-range inputs: parsing, formatting, and range validity.
    /// No Unity, clock, or scene dependency.
    /// </summary>
    internal static class DateRangeRules
    {
        internal const string Format = "yyyy/MM/dd";

        /// <summary>
        /// Parses <paramref name="text"/> as an exact <see cref="Format"/> date (invariant culture).
        /// </summary>
        internal static bool TryParseDate(string? text, out DateTime date)
        {
            date = default;
            return false;
        }

        /// <summary>
        /// True when both texts parse as <see cref="Format"/> dates and from is not after to.
        /// </summary>
        internal static bool IsValidRange(string? fromText, string? toText)
        {
            return false;
        }

        /// <summary>
        /// Formats <paramref name="date"/> as <see cref="Format"/> (invariant culture).
        /// </summary>
        internal static string FormatDate(DateTime date)
        {
            return null!;
        }
    }
}
