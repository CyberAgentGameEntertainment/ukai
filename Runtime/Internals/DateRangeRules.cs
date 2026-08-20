// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Globalization;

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
        internal static bool TryParseDate(string? text, DateTime today, out DateTime date)
        {
            return DateTime.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        /// <summary>
        /// True when <paramref name="text"/> is blank (meaning "no bound") or parses as a
        /// <see cref="Format"/> date.
        /// </summary>
        internal static bool IsBlankOrValidDate(string? text, DateTime today)
        {
            return string.IsNullOrEmpty(text) || TryParseDate(text, today, out _);
        }

        /// <summary>
        /// True when both texts are blank or parseable (<see cref="IsBlankOrValidDate"/>) and, when
        /// both actually parse, from is not after to. A blank text leaves that bound absent.
        /// </summary>
        internal static bool IsValidRange(string? fromText, string? toText, DateTime today)
        {
            if (!IsBlankOrValidDate(fromText, today) || !IsBlankOrValidDate(toText, today))
            {
                return false;
            }

            return !TryParseDate(fromText, today, out var from) || !TryParseDate(toText, today, out var to) ||
                from <= to;
        }
    }
}
