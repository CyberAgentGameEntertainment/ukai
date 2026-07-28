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

        public SearchQuery(string? text = null, string? deviceUniqueIdentifier = null,
            IEnumerable<string?>? tags = null)
        {
            Text = text ?? string.Empty;
            DeviceUniqueIdentifier = string.IsNullOrEmpty(deviceUniqueIdentifier) ? null : deviceUniqueIdentifier;
            Tags = TagRules.Normalize(tags);
        }
    }
}
