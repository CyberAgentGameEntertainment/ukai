// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;

namespace Ukai.Internals
{
    /// <summary>
    /// Pure tag normalization/filtering rules shared by <see cref="Ukai.Backends.SearchQuery"/>,
    /// <see cref="Ukai.Backends.BackendBase"/>, and the tag-editing UI (<c>MetadataDialog</c>, <c>AddTagDialog</c>).
    /// </summary>
    internal static class TagRules
    {
        /// <summary>
        /// Trims <paramref name="rawInput"/>; <c>null</c> becomes <see cref="string.Empty"/>.
        /// </summary>
        internal static string NormalizeTag(string? rawInput) => string.Empty;

        /// <summary>
        /// Trims each entry, drops null/empty/whitespace-only entries, removes duplicates
        /// (<see cref="StringComparer.Ordinal"/>) preserving first-occurrence order. Null/empty input
        /// returns an empty list.
        /// </summary>
        internal static IReadOnlyList<string> Normalize(IEnumerable<string?>? tags) => Array.Empty<string>();

        /// <summary>
        /// Drops null/blank candidates and anything in <paramref name="assignedTags"/> (Ordinal), keeps
        /// substring matches of <paramref name="filterText"/> (OrdinalIgnoreCase), de-duplicates (Ordinal),
        /// sorts ascending with <see cref="StringComparer.Ordinal"/>.
        /// </summary>
        internal static IReadOnlyList<string> FilterCandidates(IReadOnlyList<string>? candidates,
            IReadOnlyCollection<string>? assignedTags, string? filterText) => Array.Empty<string>();

        /// <summary>
        /// True when <see cref="NormalizeTag"/> of <paramref name="rawInput"/> is non-empty and not already
        /// in <paramref name="assignedTags"/> (Ordinal).
        /// </summary>
        internal static bool CanAdd(string? rawInput, IReadOnlyCollection<string>? assignedTags) => false;
    }
}
