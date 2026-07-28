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
using Ukai.Internals;
using Ukai.Internals.Serialization;
using UnityEngine;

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
            string? captureRawYaml = null;
            if (!previousUploaded)
            {
                captureRawYaml = await File.ReadAllTextAsync(yamlFilePath, cancellationToken);
            }

            metadata.Uploaded = true;
            var metadataRawYaml = SerializeMetadata(metadata);

            try
            {
                await UploadCaptureDataAsync(metadata, metadataRawYaml, captureRawYaml, cancellationToken);
            }
            catch
            {
                metadata.Uploaded = previousUploaded;
                throw;
            }

            var metaPath = Config.GetMetadataPath(yamlFilePath);
            await File.WriteAllTextAsync(metaPath, metadataRawYaml, cancellationToken);

            await RegisterTagCandidatesBestEffortAsync(metadata, cancellationToken);
        }

        /// <summary>
        /// Publishes this capture's tags to the shared vocabulary. Best-effort: the upload has already
        /// succeeded and the tags are already durable in metadata_raw_yaml and the tags column, so a
        /// failure here is logged and swallowed rather than reported as an upload failure.
        /// </summary>
        private async UniTask RegisterTagCandidatesBestEffortAsync(Metadata metadata,
            CancellationToken cancellationToken)
        {
            var tags = TagRules.Normalize(metadata.Tags);
            if (tags.Count == 0)
            {
                return;
            }

            try
            {
                await RegisterTagCandidatesAsync(tags, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <inheritdoc/>
        public async UniTask DownloadAsync(Metadata metadata, string destinationDirectory,
            CancellationToken cancellationToken = default)
        {
            var (captureRawYaml, metadataRawYaml) = await FetchCaptureDataAsync(metadata, cancellationToken);

            Directory.CreateDirectory(destinationDirectory);

            var fileName = GetCaptureFileName(metadata.CaptureConditions.CaptureDateTime);
            var yamlPath = Path.Combine(destinationDirectory, fileName + ".yaml");
            var metaPath = Path.Combine(destinationDirectory, fileName + ".meta");

            await UniTask.WhenAll(
                File.WriteAllTextAsync(yamlPath, captureRawYaml, cancellationToken).AsUniTask(),
                File.WriteAllTextAsync(metaPath, metadataRawYaml, cancellationToken).AsUniTask());
        }

        /// <inheritdoc/>
        public abstract UniTask<IReadOnlyList<Metadata>> SearchAsync(SearchQuery query,
            CancellationToken cancellationToken = default);

        /// <inheritdoc/>
        public abstract UniTask DeleteAsync(Metadata metadata, CancellationToken cancellationToken = default);

        /// <inheritdoc/>
        public abstract UniTask<IReadOnlyList<string>> FetchTagCandidatesAsync(
            CancellationToken cancellationToken = default);

        /// <inheritdoc/>
        public abstract UniTask RegisterTagCandidatesAsync(IReadOnlyList<string> tags,
            CancellationToken cancellationToken = default);

        /// <inheritdoc/>
        public abstract UniTask<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>
            FetchDeviceNameMapAsync(CancellationToken cancellationToken = default);

        /// <inheritdoc/>
        public abstract UniTask RegisterDeviceNameAsync(string deviceName,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Sends capture data to the backend transport.
        /// When <paramref name="captureRawYaml"/> is null, only metadata is sent (uploaded flag already on).
        /// </summary>
        protected abstract UniTask UploadCaptureDataAsync(Metadata metadata, string metadataRawYaml,
            string? captureRawYaml, CancellationToken cancellationToken);

        /// <summary>
        /// Fetches the latest non-null capture YAML and the latest metadata YAML for <paramref name="metadata"/>.
        /// </summary>
        protected abstract UniTask<(string CaptureRawYaml, string MetadataRawYaml)> FetchCaptureDataAsync(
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
