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
    /// <see cref="CaptureDataTransfer"/>, and the tag-editing UI (<c>MetadataDialog</c>, <c>AddTagDialog</c>).
    /// </summary>
    internal static class TagRules
    {
        /// <summary>
        /// Trims <paramref name="rawInput"/>; <c>null</c> becomes <see cref="string.Empty"/>.
        /// </summary>
        internal static string NormalizeTag(string? rawInput) => rawInput?.Trim() ?? string.Empty;

        /// <summary>
        /// Trims each entry, drops null/empty/whitespace-only entries, removes duplicates
        /// (<see cref="StringComparer.Ordinal"/>) preserving first-occurrence order. Null/empty input
        /// returns an empty list.
        /// </summary>
        internal static IReadOnlyList<string> Normalize(IEnumerable<string?>? tags)
        {
            if (tags == null)
            {
                return Array.Empty<string>();
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<string>();
            foreach (var rawTag in tags)
            {
                var normalized = NormalizeTag(rawTag);
                if (normalized.Length == 0)
                {
                    continue;
                }

                if (seen.Add(normalized))
                {
                    result.Add(normalized);
                }
            }

            return result;
        }

        /// <summary>
        /// Drops null/blank candidates and anything in <paramref name="assignedTags"/> (Ordinal), keeps
        /// substring matches of <paramref name="filterText"/> (OrdinalIgnoreCase), de-duplicates (Ordinal),
        /// sorts ascending with <see cref="StringComparer.Ordinal"/>.
        /// </summary>
        /// <remarks>
        /// <paramref name="filterText"/> blankness uses <see cref="string.IsNullOrEmpty"/>, not a trim-based
        /// definition: a whitespace-only filter (e.g. a single space) is a legitimate substring to search
        /// for, not "no filter".
        /// </remarks>
        internal static IReadOnlyList<string> FilterCandidates(IReadOnlyList<string>? candidates,
            IReadOnlyCollection<string>? assignedTags, string? filterText)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return Array.Empty<string>();
            }

            var assigned = new HashSet<string>(assignedTags ?? Array.Empty<string>(), StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<string>();
            foreach (var candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate) || assigned.Contains(candidate))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(filterText) &&
                    candidate.IndexOf(filterText, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                if (seen.Add(candidate))
                {
                    result.Add(candidate);
                }
            }

            result.Sort(StringComparer.Ordinal);
            return result;
        }

        /// <summary>
        /// True when <see cref="NormalizeTag"/> of <paramref name="rawInput"/> is non-empty and not already
        /// in <paramref name="assignedTags"/> (Ordinal).
        /// </summary>
        internal static bool CanAdd(string? rawInput, IReadOnlyCollection<string>? assignedTags)
        {
            var normalized = NormalizeTag(rawInput);
            if (normalized.Length == 0)
            {
                return false;
            }

            if (assignedTags == null)
            {
                return true;
            }

            foreach (var assignedTag in assignedTags)
            {
                if (string.Equals(assignedTag, normalized, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
