// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Backends;
using UnityEngine;

namespace Ukai.Internals
{
    /// <summary>
    /// Process-wide, in-memory cache of the backend device-name map. Fetched from the backend once
    /// per process, lazily on first need; never persisted to disk.
    /// </summary>
    internal sealed class DeviceNameMapCache
    {
        /// <summary>
        /// Process-wide instance. <see cref="Config.DeviceNames"/> defaults to this.
        /// </summary>
        internal static DeviceNameMapCache Shared => null!;

        /// <summary>
        /// Drops the process-wide <see cref="Shared"/> instance so the next access creates a fresh one.
        /// </summary>
        internal static void DisposeInstance()
        {
        }

        internal DeviceNameMapCache(ILogger? logger = null)
        {
        }

        /// <summary>
        /// Returns the map, fetching from <paramref name="backend"/> on first need. Returns empty
        /// (cache stays unpopulated) when <paramref name="backend"/> is null or the fetch fails; a
        /// failed fetch is logged and retried on the next call.
        /// </summary>
        internal UniTask<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>> GetAsync(
            IBackend? backend, CancellationToken cancellationToken = default)
        {
            return default;
        }

        /// <summary>
        /// Replaces the entry with the given identifier (or appends it) in an already-populated cache.
        /// No-op when the cache is not yet populated -- the eventual fetch returns the latest row per
        /// identifier, so it will include the just-registered name anyway.
        /// </summary>
        internal void Set(string deviceUniqueIdentifier, string deviceName)
        {
        }

        /// <summary>
        /// Returns the device name for the identifier, or <see cref="string.Empty"/> on miss or null
        /// identifier.
        /// </summary>
        internal static string FindName(
            IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> map,
            string? deviceUniqueIdentifier)
        {
            return null!;
        }
    }
}
