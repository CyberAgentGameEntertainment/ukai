// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Globalization;

namespace Ukai.Internals
{
    /// <summary>
    /// Pure rules for the date-range inputs: parsing, formatting, and range validity. No Unity or
    /// scene dependency; <paramref name="today"/>-taking members read the clock through their caller
    /// so the rules stay pure and deterministic to test.
    /// </summary>
    internal static class DateRangeRules
    {
        internal const string Format = "yyyy/MM/dd";

        /// <summary>
        /// Parses <paramref name="text"/> as <c>yyyy/M/d</c> (also accepting a zero-padded
        /// <see cref="Format"/>), or as <c>M/d</c> with the year taken from <paramref name="today"/>.
        /// Invariant culture; surrounding whitespace is ignored.
        /// </summary>
        internal static bool TryParseDate(string? text, DateTime today, out DateTime date)
        {
            date = default;
            var trimmed = text?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                return false;
            }

            var parts = trimmed.Split('/');
            return parts.Length switch
            {
                3 => TryBuildDate(parts[0], parts[1], parts[2], out date),
                // ponytail: the year segment accepts any digit count (int-parseable, within
                // DateTime's 1-9999 range), so a mistyped short year (e.g. "26/8/5") silently parses
                // as year 26 instead of erroring -- an empty result set rather than an ErrorDialog.
                // Upgrade path: require the year segment to be exactly 4 digits.
                2 => TryBuildDate(today.Year.ToString(CultureInfo.InvariantCulture), parts[0], parts[1], out date),
                _ => false,
            };
        }

        private static bool TryBuildDate(string yearText, string monthText, string dayText, out DateTime date)
        {
            date = default;
            if (!TryParseDigits(yearText, out var year) || !TryParseDigits(monthText, out var month) ||
                !TryParseDigits(dayText, out var day))
            {
                return false;
            }

            try
            {
                date = new DateTime(year, month, day);
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        private static bool TryParseDigits(string text, out int value) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);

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
