// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Datastore;
using Ukai.Internals.Serialization;

namespace Ukai.Backends
{
    /// <summary>
    /// Base implementation of <see cref="IBackend"/> that provides the upload/download template methods
    /// (uploaded-flag control, local metadata overwrite, downloaded file layout) shared by all backends.
    /// </summary>
    public abstract class BackendBase : IBackend
    {
        /// <inheritdoc/>
        public async UniTask UploadAsync(Metadata metadata, string? yamlFilePath = null,
            CancellationToken cancellationToken = default)
        {
            if (yamlFilePath == null)
            {
                return;
            }

            var previousUploaded = metadata.Uploaded;
            string? captureYaml = null;
            if (!previousUploaded)
            {
                captureYaml = await File.ReadAllTextAsync(yamlFilePath, cancellationToken).ConfigureAwait(false);
            }

            metadata.Uploaded = true;
            var metadataYaml = SerializeMetadata(metadata);

            try
            {
                await UploadCaptureDataAsync(metadata, metadataYaml, captureYaml, cancellationToken);
            }
            catch
            {
                metadata.Uploaded = previousUploaded;
                throw;
            }

            var metaPath = Config.GetMetadataPath(yamlFilePath);
            await File.WriteAllTextAsync(metaPath, metadataYaml, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public async UniTask DownloadAsync(Metadata metadata, string destinationDirectory,
            CancellationToken cancellationToken = default)
        {
            var (captureYaml, metadataYaml) = await FetchCaptureDataAsync(metadata, cancellationToken);

            Directory.CreateDirectory(destinationDirectory);

            var fileName = GetCaptureFileName(metadata.CaptureConditions.CaptureDateTime);
            var yamlPath = Path.Combine(destinationDirectory, fileName + ".yaml");
            var metaPath = Path.Combine(destinationDirectory, fileName + ".meta");

            // useCurrentSynchronizationContext: false for the same reason the raw Task awaits in
            // UploadAsync use ConfigureAwait(false): AsUniTask() defaults to posting the completion
            // to the current synchronization context, which deadlocks sync-over-async callers
            // (e.g. Assert.ThrowsAsync) that block the main thread while waiting.
            await UniTask.WhenAll(
                File.WriteAllTextAsync(yamlPath, captureYaml, cancellationToken)
                    .AsUniTask(useCurrentSynchronizationContext: false),
                File.WriteAllTextAsync(metaPath, metadataYaml, cancellationToken)
                    .AsUniTask(useCurrentSynchronizationContext: false));
        }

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
        protected static string SerializeMetadata(Metadata metadata) => MetadataYamlSerializer.Serialize(metadata);

        /// <summary>
        /// Deserializes <paramref name="metadataYaml"/> using Ukai's default YAML conventions.
        /// </summary>
        protected static Metadata DeserializeMetadata(string metadataYaml) =>
            MetadataYamlSerializer.Deserialize(metadataYaml);

        /// <summary>
        /// Returns <paramref name="captureDateTime"/> formatted as <see cref="Config.CaptureTimestampFormat"/> (no extension).
        /// </summary>
        internal static string GetCaptureFileName(DateTime captureDateTime) =>
            captureDateTime.ToString(Config.CaptureTimestampFormat);
    }
}
