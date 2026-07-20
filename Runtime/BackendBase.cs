// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Datastore;

namespace Ukai
{
    /// <summary>
    /// Base implementation of <see cref="IBackend"/> that provides the upload/download template methods
    /// (uploaded-flag control, local metadata overwrite, downloaded file layout) shared by all backends.
    /// </summary>
    public abstract class BackendBase : IBackend
    {
        /// <inheritdoc/>
        public UniTask UploadAsync(Metadata metadata, string? yamlFilePath = null,
            CancellationToken cancellationToken = default) => UniTask.CompletedTask;

        /// <inheritdoc/>
        public UniTask DownloadAsync(Metadata metadata, string destinationDirectory,
            CancellationToken cancellationToken = default) => UniTask.CompletedTask;

        /// <inheritdoc/>
        public abstract UniTask<IReadOnlyList<Metadata>> SearchAsync(string query,
            string? deviceUniqueIdentifier = null, CancellationToken cancellationToken = default);

        /// <inheritdoc/>
        public abstract UniTask DeleteAsync(Metadata metadata, CancellationToken cancellationToken = default);

        /// <inheritdoc/>
        public abstract UniTask<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>
            FetchDeviceNameMapAsync(CancellationToken cancellationToken = default);

        /// <inheritdoc/>
        public abstract UniTask RegisterDeviceNameAsync(string deviceName,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Sends capture data to the backend transport.
        /// When <paramref name="captureYaml"/> is null, only metadata is sent (uploaded flag already on).
        /// </summary>
        protected abstract UniTask UploadCaptureDataAsync(Metadata metadata, string metadataYaml,
            string? captureYaml, CancellationToken cancellationToken);

        /// <summary>
        /// Fetches the latest non-null capture YAML and the latest metadata YAML for <paramref name="metadata"/>.
        /// </summary>
        protected abstract UniTask<(string CaptureYaml, string MetadataYaml)> FetchCaptureDataAsync(
            Metadata metadata, CancellationToken cancellationToken);

        /// <summary>
        /// Serializes <paramref name="metadata"/> using Ukai's default YAML conventions.
        /// </summary>
        protected static string SerializeMetadata(Metadata metadata) => null!;

        /// <summary>
        /// Deserializes <paramref name="metadataYaml"/> using Ukai's default YAML conventions.
        /// </summary>
        protected static Metadata DeserializeMetadata(string metadataYaml) => null!;

        /// <summary>
        /// Returns <paramref name="captureDateTime"/> formatted as "yyyyMMddHHmmssfff" (no extension).
        /// </summary>
        internal static string GetCaptureFileName(DateTime captureDateTime) => null!;
    }
}
