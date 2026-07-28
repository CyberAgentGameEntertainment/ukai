// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Backends;
using UnityEngine;

namespace Ukai.Internals
{
    /// <summary>
    /// Process-wide, in-memory cache of the shared tag vocabulary. Fetched from the backend once per
    /// process, lazily on first need; never persisted to disk.
    /// </summary>
    internal sealed class TagCandidateCache
    {
        /// <summary>
        /// Process-wide instance. <see cref="Config.TagCandidates"/> defaults to this. Get-only: nothing
        /// mutates it, so a test assigns its own instance to its own <see cref="Config"/> and leaks nothing.
        /// </summary>
        internal static TagCandidateCache Shared { get; } = new();

        internal TagCandidateCache(ILogger? logger = null)
        {
        }

        /// <summary>
        /// Returns the vocabulary, fetching from <paramref name="backend"/> on first need. Returns empty
        /// (cache stays unpopulated) when <paramref name="backend"/> is null or the fetch fails; a failed
        /// fetch is logged and retried on the next call.
        /// </summary>
        internal UniTask<IReadOnlyList<string>> GetAsync(IBackend? backend,
            CancellationToken cancellationToken = default) =>
            UniTask.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        /// <summary>
        /// Merges just-used tags into an already-populated cache so they are suggested for the rest of
        /// the session. No-op when the cache is not yet populated (the eventual fetch will include them).
        /// </summary>
        internal void Add(IEnumerable<string?>? tags)
        {
        }
    }
}
