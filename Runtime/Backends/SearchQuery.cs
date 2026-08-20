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
        /// Parses the search syntax: whitespace-separated tokens; <c>from:</c>/<c>to:</c> (yyyy/MM/dd),
        /// <c>device:&lt;id&gt;</c>, repeatable <c>tag:&lt;value&gt;</c> (AND-matched); double-quote a
        /// value containing whitespace (e.g. <c>tag:"foo bar"</c>). A token starting with a double quote,
        /// or an unrecognized key, is treated as free text. Bare tokens join into <see cref="Text"/>.
        /// </summary>
        /// <exception cref="ArgumentException">A non-empty <c>from:</c>/<c>to:</c> value fails to parse.</exception>
        public static SearchQuery Parse(string? query, DateTime today) => null!;

        /// <summary>
        /// True when <paramref name="query"/> is non-blank and every <c>from:</c>/<c>to:</c> value in it
        /// parses -- the condition under which <see cref="Parse(string?, DateTime)"/> would succeed
        /// without throwing.
        /// </summary>
        internal static bool IsSearchable(string? query, DateTime today) => false;

        /// <summary>
        /// Returns this query unchanged if it has any date bound; otherwise returns a copy with both
        /// bounds set to <paramref name="today"/>. Callers may compare the result to this instance by
        /// reference to detect whether the substitution occurred.
        /// </summary>
        public SearchQuery WithDefaultDateRange(DateTime today) => null!;

        /// <exception cref="ArgumentException">A non-empty <c>from:</c>/<c>to:</c> value fails to parse.</exception>
        public static SearchQuery Parse(string? query)
        {
            if (string.IsNullOrEmpty(query))
            {
                return new SearchQuery();
            }

            string? deviceUniqueIdentifier = null;
            var tags = new List<string>();
            var bareTokens = new List<string>();
            DateTime? from = null;
            DateTime? to = null;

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
                            from = ParseDateTokenValue(value, keyValue);
                            continue;
                        case "to":
                            to = ParseDateTokenValue(value, keyValue);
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

        /// <summary>
        /// Formats this query back into the search syntax <see cref="Parse"/> accepts, in canonical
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
            return null;
        }

        /// <summary>An empty value means "no bound"; a non-empty unparseable value fails.</summary>
        private static bool TryParseDateTokenValue(string value, DateTime today, out DateTime? date)
        {
            date = null;
            return false;
        }

        /// <summary>An empty value means "no bound"; a non-empty unparseable value is rejected.</summary>
        private static DateTime? ParseDateTokenValue(string token, string value)
        {
            if (value.Length == 0)
            {
                return null;
            }

            if (!DateRangeRules.TryParseDate(value, DateTime.Today, out var date))
            {
                throw new ArgumentException($"Invalid date in '{token}'; expected {DateRangeRules.Format}.");
            }

            return date;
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
