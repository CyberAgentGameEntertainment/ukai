// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Ukai.Internals;

namespace Ukai.Backends
{
    /// <summary>
    /// Search parameters for <see cref="IBackend.SearchAsync"/>.
    /// </summary>
    public sealed class SearchQuery
    {
        /// <summary>Free-text filter. Never null; an empty string means no text filter.</summary>
        public string Text { get; }

        /// <summary>Device to restrict the search to. Null means all devices.</summary>
        public string? DeviceUniqueIdentifier { get; }

        /// <summary>
        /// Tags every matching row must carry (AND semantics). Never null; an empty list means no tag
        /// filter. Entries are trimmed, non-blank, and distinct (<see cref="StringComparer.Ordinal"/>).
        /// </summary>
        public IReadOnlyList<string> Tags { get; }

        /// <summary>
        /// Inclusive first day of the capture date-time range (date component only). Null means no
        /// lower bound.
        /// </summary>
        public DateTime? From { get; }

        /// <summary>
        /// Inclusive last day of the capture date-time range (date component only); the whole day is
        /// included. Null means no upper bound.
        /// </summary>
        public DateTime? To { get; }

        public SearchQuery(string? text = null, string? deviceUniqueIdentifier = null,
            IEnumerable<string?>? tags = null, DateTime? from = null, DateTime? to = null)
        {
            Text = text ?? string.Empty;
            DeviceUniqueIdentifier = string.IsNullOrEmpty(deviceUniqueIdentifier) ? null : deviceUniqueIdentifier;
            Tags = TagRules.Normalize(tags);
            From = from?.Date;
            To = to?.Date;
        }

        /// <summary>
        /// Parses the search syntax: whitespace-separated tokens; <c>from:</c>/<c>to:</c>
        /// (<c>yyyy/MM/dd</c>, <c>yyyy/M/d</c>, or <c>M/d</c> with <paramref name="today"/>'s year),
        /// <c>device:&lt;id&gt;</c>, repeatable <c>tag:&lt;value&gt;</c> (AND-matched); double-quote a
        /// value containing whitespace (e.g. <c>tag:"foo bar"</c>). A token starting with a double quote,
        /// or an unrecognized key, is treated as free text. Bare tokens join into <see cref="Text"/>.
        /// </summary>
        /// <exception cref="ArgumentException">A non-empty <c>from:</c>/<c>to:</c> value fails to parse.</exception>
        public static SearchQuery Parse(string? query, DateTime today)
        {
            return ParseOrNull(query, today, out var invalidDateToken) ??
                   throw new ArgumentException(
                       $"Invalid date in '{invalidDateToken}'; expected {DateRangeRules.Format}.");
        }

        /// <summary>
        /// True when <paramref name="query"/> is non-blank and, if it contains a <c>from:</c>/<c>to:</c>
        /// token, every such value parses -- the gate for enabling the Search action in
        /// <c>DownloadDialog</c>.
        /// </summary>
        internal static bool IsSearchable(string? query, DateTime today) =>
            !string.IsNullOrWhiteSpace(query) && ParseOrNull(query, today, out _) != null;

        /// <summary>
        /// Returns a copy with both bounds set to <paramref name="today"/> when this query has
        /// neither bound set; otherwise returns this instance unchanged.
        /// </summary>
        public SearchQuery WithDefaultDateRange(DateTime today) =>
            From == null && To == null ? new SearchQuery(Text, DeviceUniqueIdentifier, Tags, today, today) : this;

        /// <summary>Convenience overload that reads <see cref="DateTime.Today"/>.</summary>
        /// <exception cref="ArgumentException">A non-empty <c>from:</c>/<c>to:</c> value fails to parse.</exception>
        public static SearchQuery Parse(string? query) => Parse(query, DateTime.Today);

        /// <summary>
        /// Formats this query back into the search syntax <see cref="Parse(string?)"/> accepts, in canonical
        /// order: from, to, device, tags, then text. Values containing whitespace are double-quoted.
        /// </summary>
        public string ToQueryString()
        {
            var parts = new List<string>();

            if (From != null)
            {
                parts.Add($"from:{From.Value.ToString(DateRangeRules.Format)}");
            }

            if (To != null)
            {
                parts.Add($"to:{To.Value.ToString(DateRangeRules.Format)}");
            }

            if (DeviceUniqueIdentifier != null)
            {
                parts.Add($"device:{QuoteIfNeeded(DeviceUniqueIdentifier)}");
            }

            parts.AddRange(Tags.Select(tag => $"tag:{QuoteIfNeeded(tag)}"));

            if (Text.Length > 0)
            {
                parts.Add(QuoteIfNeeded(Text));
            }

            return string.Join(" ", parts);
        }

        /// <summary>Non-throwing core of <see cref="Parse(string?, DateTime)"/>; null on a bad date.</summary>
        private static SearchQuery? ParseOrNull(string? query, DateTime today, out string? invalidDateToken)
        {
            invalidDateToken = null;

            if (string.IsNullOrEmpty(query))
            {
                return new SearchQuery();
            }

            string? deviceUniqueIdentifier = null;
            var tags = new List<string>();
            var bareTokens = new List<string>();
            DateTime? from = null;
            DateTime? to = null;

            bool TryParseBound(string keyValue, out DateTime? bound) =>
                TryParseDateTokenValue(keyValue, today, out bound);

            foreach (var (value, startedQuoted) in Tokenize(query))
            {
                var colonIndex = startedQuoted ? -1 : value.IndexOf(':');
                if (colonIndex >= 0)
                {
                    var key = value[..colonIndex];
                    var keyValue = value[(colonIndex + 1)..];
                    switch (key)
                    {
                        case "from":
                            if (!TryParseBound(keyValue, out from))
                            {
                                invalidDateToken = value;
                                return null;
                            }

                            continue;
                        case "to":
                            if (!TryParseBound(keyValue, out to))
                            {
                                invalidDateToken = value;
                                return null;
                            }

                            continue;
                        case "device":
                            deviceUniqueIdentifier = keyValue;
                            continue;
                        case "tag":
                            tags.Add(keyValue);
                            continue;
                    }
                }

                bareTokens.Add(value);
            }

            return new SearchQuery(string.Join(" ", bareTokens), deviceUniqueIdentifier, tags, from, to);
        }

        /// <summary>An empty value means "no bound"; a non-empty unparseable value fails.</summary>
        private static bool TryParseDateTokenValue(string value, DateTime today, out DateTime? date)
        {
            if (value.Length == 0)
            {
                date = null;
                return true;
            }

            if (!DateRangeRules.TryParseDate(value, today, out var parsed))
            {
                date = null;
                return false;
            }

            date = parsed;
            return true;
        }

        private static string QuoteIfNeeded(string value) => value.Any(char.IsWhiteSpace) ? $"\"{value}\"" : value;

        /// <summary>
        /// Splits <paramref name="query"/> on whitespace, honoring double quotes so a quoted value may
        /// contain whitespace (the quote characters themselves are stripped from the returned value).
        /// An unterminated quote runs leniently to the end of the input rather than erroring.
        /// </summary>
        private static List<(string Value, bool StartedQuoted)> Tokenize(string query)
        {
            var tokens = new List<(string, bool)>();
            var i = 0;
            while (i < query.Length)
            {
                while (i < query.Length && char.IsWhiteSpace(query[i]))
                {
                    i++;
                }

                if (i >= query.Length)
                {
                    break;
                }

                var startedQuoted = query[i] == '"';
                var insideQuotes = false;
                var value = new StringBuilder();
                while (i < query.Length)
                {
                    var c = query[i];
                    if (c == '"')
                    {
                        insideQuotes = !insideQuotes;
                        i++;
                        continue;
                    }

                    if (!insideQuotes && char.IsWhiteSpace(c))
                    {
                        break;
                    }

                    value.Append(c);
                    i++;
                }

                tokens.Add((value.ToString(), startedQuoted));
            }

            return tokens;
        }
    }
}
