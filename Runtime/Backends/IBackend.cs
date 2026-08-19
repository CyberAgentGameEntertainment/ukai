// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Datastore;

namespace Ukai.Backends
{
    /// <summary>
    /// Abstraction for a backend that stores and retrieves capture data and metadata.
    /// </summary>
    public interface IBackend
    {
        /// <summary>
        /// Uploads capture data to the backend.
        /// Metadata is always overwritten; the capture YAML body is uploaded only when not yet uploaded.
        /// </summary>
        UniTask UploadAsync(Metadata metadata, string? yamlFilePath = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Searches metadata on the backend. <paramref name="query"/> uses the search syntax (see
        /// <see cref="SearchQuery.Parse"/>): whitespace-separated tokens; <c>from:</c>/<c>to:</c>
        /// (yyyy/MM/dd), <c>device:&lt;id&gt;</c>, repeatable <c>tag:&lt;value&gt;</c> (AND-matched),
        /// double quotes for values containing whitespace; bare tokens are free text.
        /// </summary>
        UniTask<IReadOnlyList<Metadata>> SearchAsync(string query,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetches the shared tag-candidate vocabulary.
        /// </summary>
        UniTask<IReadOnlyList<string>> FetchTagCandidatesAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Registers tags not yet in the shared vocabulary. Already-known tags are ignored.
        /// </summary>
        UniTask RegisterTagCandidatesAsync(IReadOnlyList<string> tags,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Downloads the capture data body (YAML) and metadata, saving them under <paramref name="destinationDirectory"/>.
        /// </summary>
        UniTask DownloadAsync(Metadata metadata, string destinationDirectory,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes the capture data and metadata from the backend.
        /// </summary>
        UniTask DeleteAsync(Metadata metadata, CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetches the device name map from the backend.
        /// </summary>
        UniTask<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>> FetchDeviceNameMapAsync(
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Registers (overwrites) this device's name on the backend.
        /// </summary>
        UniTask RegisterDeviceNameAsync(string deviceName, CancellationToken cancellationToken = default);
    }
}
