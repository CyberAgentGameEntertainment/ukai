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
    /// Process-wide, in-memory cache of the backend device-name map. Fetched from the backend once per
    /// process, lazily on first need; never persisted to disk.
    /// </summary>
    internal sealed class DeviceNameMapCache
    {
        private static DeviceNameMapCache? s_shared;

        /// <summary>
        /// Process-wide instance. <see cref="Config.DeviceNames"/> defaults to this. A test that wants
        /// isolation assigns its own instance to its own <see cref="Config"/> instead of using this one.
        /// Reset via <see cref="DisposeInstance"/> on every Play Mode entry (see
        /// <c>Editor/Initializer.cs</c>) -- this project disables domain reload, so without that reset a
        /// cache populated during one Play Mode session (e.g. a Play Mode test run) would otherwise stay
        /// populated for every later Play Mode session in the same Editor process.
        /// </summary>
        internal static DeviceNameMapCache Shared => s_shared ??= new DeviceNameMapCache();

        /// <summary>
        /// Drops the process-wide <see cref="Shared"/> instance so the next access creates a fresh one.
        /// </summary>
        internal static void DisposeInstance()
        {
            s_shared = null;
        }

        private readonly ILogger? _logger;

        private List<(string DeviceUniqueIdentifier, string DeviceName)>? _cached;

        private bool _isFetching;

        // Fan-out for concurrent first callers: a UniTaskCompletionSource supports exactly one
        // registered continuation (UniTaskCompletionSourceCore throws "Already continuation registered"
        // on a second concurrent await), so late arrivals get their own waiter instead of sharing the
        // in-flight fetch's own awaiter; the fetch broadcasts its outcome to every waiter on completion.
        private readonly
            List<UniTaskCompletionSource<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>>
            _waiters = new();

        internal DeviceNameMapCache(ILogger? logger = null) => _logger = logger;

        /// <summary>
        /// Returns the map, fetching from <paramref name="backend"/> on first need. Returns empty
        /// (cache stays unpopulated) when <paramref name="backend"/> is null or the fetch fails; a
        /// failed fetch is logged and retried on the next call.
        /// </summary>
        internal async UniTask<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>> GetAsync(
            IBackend? backend, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_cached != null)
            {
                return _cached;
            }

            if (backend == null)
            {
                return Array.Empty<(string, string)>();
            }

            if (_isFetching)
            {
                var waiter =
                    new UniTaskCompletionSource<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>();
                _waiters.Add(waiter);
                return await waiter.Task;
            }

            _isFetching = true;
            try
            {
                var fetched = await backend.FetchDeviceNameMapAsync(cancellationToken);
                // Deliberately not sorted: ConditionsDialog maps dropdown indices to map positions, so
                // the backend's row order must be preserved.
                _cached = new List<(string DeviceUniqueIdentifier, string DeviceName)>(fetched);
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
                var empty = Array.Empty<(string, string)>();
                BroadcastToWaiters(waiter => waiter.TrySetResult(empty));
                return empty;
            }
            finally
            {
                _isFetching = false;
            }
        }

        private void BroadcastToWaiters(
            Action<UniTaskCompletionSource<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>> complete)
        {
            foreach (var waiter in _waiters)
            {
                complete(waiter);
            }

            _waiters.Clear();
        }

        /// <summary>
        /// Replaces the entry with the given identifier (or appends it) in an already-populated cache,
        /// so the just-registered name is visible for the rest of the session without a refetch. Unlike
        /// <see cref="TagCandidateCache.Add"/>'s merge, this replaces by key: a device name is an
        /// overwrite, not a vocabulary union. No-op when the cache is not yet populated -- the eventual
        /// fetch returns the latest row per identifier, so it will include the just-registered name.
        /// </summary>
        internal void Set(string deviceUniqueIdentifier, string deviceName)
        {
            if (_cached == null)
            {
                return;
            }

            // Copy-on-write, like TagCandidateCache.Add: lists already returned by GetAsync stay
            // stable snapshots even when a registration lands while a dialog is holding one.
            var updated = new List<(string DeviceUniqueIdentifier, string DeviceName)>(_cached);
            var index = updated.FindIndex(entry => entry.DeviceUniqueIdentifier == deviceUniqueIdentifier);
            if (index >= 0)
            {
                updated[index] = (deviceUniqueIdentifier, deviceName);
            }
            else
            {
                updated.Add((deviceUniqueIdentifier, deviceName));
            }

            _cached = updated;
        }

        /// <summary>
        /// Returns the device name for the identifier, or <see cref="string.Empty"/> on miss or null
        /// identifier.
        /// </summary>
        internal static string FindName(
            IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> map,
            string? deviceUniqueIdentifier)
        {
            foreach (var entry in map)
            {
                if (entry.DeviceUniqueIdentifier == deviceUniqueIdentifier)
                {
                    return entry.DeviceName;
                }
            }

            return string.Empty;
        }
    }
}
