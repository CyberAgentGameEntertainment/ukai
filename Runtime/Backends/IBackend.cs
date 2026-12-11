// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Threading;
using Ukai.Datastore;
using UnityEngine;

namespace Ukai.Backends
{
    /// <summary>
    /// Abstraction for a backend transport that stores and retrieves capture data and metadata.
    /// Every method is a single round trip; Ukai's own rules (uploaded-flag control, local file layout,
    /// tag-candidate registration, search-syntax parsing) live on the Ukai side, in the internal
    /// <c>CaptureDataTransfer</c> orchestrator, not in implementations of this interface. A third-party
    /// backend therefore only has to move data across the wire and back -- including, for
    /// <see cref="SearchAsync"/>, converting <c>metadata_raw_yaml</c> rows to <see cref="Metadata"/> via
    /// the public <see cref="MetadataYamlSerializer"/> rather than any Ukai-specific logic of its own.
    /// </summary>
    public interface IBackend
    {
        /// <summary>
        /// Sends capture data to the backend.
        /// When <paramref name="captureRawYaml"/> is null, only metadata is sent (the caller has already
        /// turned the uploaded flag on for a previously-uploaded capture).
        /// </summary>
        /// <remarks>
        /// Low-level transport call. UI code should not call this directly -- go through
        /// <c>CaptureDataTransfer.UploadAsync</c>, which owns the uploaded-flag and local-file rules above.
        /// <paramref name="metadata"/>.Tags is either null or already normalized (trimmed, non-blank,
        /// distinct by <see cref="System.StringComparer.Ordinal"/>) by that same caller, matching the
        /// guarantee <see cref="SearchQuery.Tags"/> documents -- implementations must not re-normalize.
        /// </remarks>
        Awaitable UploadCaptureDataAsync(Metadata metadata, string metadataRawYaml, string? captureRawYaml,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetches the latest non-null capture YAML and the latest metadata YAML for <paramref name="metadata"/>.
        /// </summary>
        /// <remarks>
        /// Low-level transport call. UI code should not call this directly -- go through
        /// <c>CaptureDataTransfer.DownloadAsync</c>, which owns the downloaded-file layout rules above.
        /// </remarks>
        Awaitable<(string CaptureRawYaml, string MetadataRawYaml)> FetchCaptureDataAsync(Metadata metadata,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Searches metadata on the backend. Every criterion on <paramref name="query"/> is AND-matched.
        /// </summary>
        Awaitable<IReadOnlyList<Metadata>>
            SearchAsync(SearchQuery query, CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetches the shared tag-candidate vocabulary.
        /// </summary>
        Awaitable<IReadOnlyList<string>> FetchTagCandidatesAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Registers tags not yet in the shared vocabulary. Already-known tags are ignored.
        /// </summary>
        Awaitable RegisterTagCandidatesAsync(IReadOnlyList<string> tags, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes the capture data and metadata from the backend.
        /// </summary>
        Awaitable DeleteAsync(Metadata metadata, CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetches the device name map from the backend.
        /// </summary>
        Awaitable<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>> FetchDeviceNameMapAsync(
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Registers (overwrites) this device's name on the backend.
        /// </summary>
        Awaitable RegisterDeviceNameAsync(string deviceName, CancellationToken cancellationToken = default);
    }
}
