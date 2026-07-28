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

        private readonly ILogger? _logger;

        private List<string>? _cached;

        private bool _isFetching;

        // Fan-out for concurrent first callers: a UniTaskCompletionSource supports exactly one
        // registered continuation (UniTaskCompletionSourceCore throws "Already continuation registered"
        // on a second concurrent await), so late arrivals get their own waiter instead of sharing the
        // in-flight fetch's own awaiter; the fetch broadcasts its outcome to every waiter on completion.
        private readonly List<UniTaskCompletionSource<IReadOnlyList<string>>> _waiters = new();

        internal TagCandidateCache(ILogger? logger = null) => _logger = logger;

        /// <summary>
        /// Returns the vocabulary, fetching from <paramref name="backend"/> on first need. Returns empty
        /// (cache stays unpopulated) when <paramref name="backend"/> is null or the fetch fails; a failed
        /// fetch is logged and retried on the next call.
        /// </summary>
        internal async UniTask<IReadOnlyList<string>> GetAsync(IBackend? backend,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_cached != null)
            {
                return _cached;
            }

            if (backend == null)
            {
                return Array.Empty<string>();
            }

            if (_isFetching)
            {
                var waiter = new UniTaskCompletionSource<IReadOnlyList<string>>();
                _waiters.Add(waiter);
                return await waiter.Task;
            }

            _isFetching = true;
            try
            {
                var fetched = await backend.FetchTagCandidatesAsync(cancellationToken);
                var normalized = new List<string>(TagRules.Normalize(fetched));
                normalized.Sort(StringComparer.Ordinal);
                _cached = normalized;
                BroadcastToWaiters(waiter => waiter.TrySetResult(_cached));
                return _cached;
            }
            catch (OperationCanceledException)
            {
                BroadcastToWaiters(waiter => waiter.TrySetCanceled(cancellationToken));
                throw;
            }
            catch (Exception e)
            {
                (_logger ?? Debug.unityLogger).LogException(e);
                var empty = Array.Empty<string>();
                BroadcastToWaiters(waiter => waiter.TrySetResult(empty));
                return empty;
            }
            finally
            {
                _isFetching = false;
            }
        }

        private void BroadcastToWaiters(Action<UniTaskCompletionSource<IReadOnlyList<string>>> complete)
        {
            foreach (var waiter in _waiters)
            {
                complete(waiter);
            }

            _waiters.Clear();
        }

        /// <summary>
        /// Merges just-used tags into an already-populated cache so they are suggested for the rest of
        /// the session. No-op when the cache is not yet populated (the eventual fetch will include them).
        /// </summary>
        internal void Add(IEnumerable<string?>? tags)
        {
            if (_cached == null || tags == null)
            {
                return;
            }

            var merged = new HashSet<string>(_cached, StringComparer.Ordinal);
            foreach (var tag in TagRules.Normalize(tags))
            {
                merged.Add(tag);
            }

            var sorted = new List<string>(merged);
            sorted.Sort(StringComparer.Ordinal);
            _cached = sorted;
        }
    }
}
