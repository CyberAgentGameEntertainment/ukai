// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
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
        public static SearchQuery Parse(string? query) => null!;

        /// <summary>
        /// Formats this query back into the search syntax <see cref="Parse"/> accepts, in canonical
        /// order: from, to, device, tags, then text. Values containing whitespace are double-quoted.
        /// </summary>
        public string ToQueryString() => null!;
    }
}
