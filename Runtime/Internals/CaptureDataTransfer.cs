// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Backends;
using Ukai.Datastore;
using UnityEngine;

namespace Ukai.Internals
{
    /// <summary>
    /// Orchestrates upload/download of capture data over an <see cref="IBackend"/> transport: uploaded-flag
    /// control, local metadata overwrite, downloaded file layout, and best-effort tag-candidate
    /// registration. See <see cref="IBackend"/> for why this lives here rather than in the transport itself.
    /// </summary>
    internal static class CaptureDataTransfer
    {
        /// <summary>
        /// Uploads capture data through <paramref name="backend"/>.
        /// Metadata is always overwritten; the capture YAML body (read from <paramref name="yamlFilePath"/>)
        /// is sent only when not yet uploaded.
        /// </summary>
        internal static async UniTask UploadAsync(IBackend backend, Metadata metadata, string yamlFilePath,
            CancellationToken cancellationToken = default)
        {
            var previousUploaded = metadata.Uploaded;
            string? captureRawYaml = null;
            if (!previousUploaded)
            {
                captureRawYaml = await File.ReadAllTextAsync(yamlFilePath, cancellationToken);
            }

            metadata.Uploaded = true;

            // Normalized here, before Serialize, so metadataRawYaml (sent to the backend and written
            // locally) and metadata.Tags (also sent to the backend as-is, e.g. for BigQueryBackend's
            // "tags" column) never disagree. This is the one guarantee IBackend.UploadCaptureDataAsync
            // documents for metadata.Tags -- implementations must not re-normalize.
            var normalizedTags = TagRules.Normalize(metadata.Tags);
            metadata.Tags = normalizedTags.Count > 0 ? new List<string>(normalizedTags) : null;
            var metadataRawYaml = MetadataYamlSerializer.Serialize(metadata);

            try
            {
                await backend.UploadCaptureDataAsync(metadata, metadataRawYaml, captureRawYaml, cancellationToken);
            }
            catch
            {
                metadata.Uploaded = previousUploaded;
                throw;
            }

            var metaPath = Config.GetMetadataPath(yamlFilePath);
            await File.WriteAllTextAsync(metaPath, metadataRawYaml, cancellationToken);

            await RegisterTagCandidatesBestEffortAsync(backend, normalizedTags, cancellationToken);
        }

        /// <summary>
        /// Downloads the capture data body (YAML) and metadata through <paramref name="backend"/>, saving
        /// them under <paramref name="destinationDirectory"/>.
        /// </summary>
        internal static async UniTask DownloadAsync(IBackend backend, Metadata metadata, string destinationDirectory,
            CancellationToken cancellationToken = default)
        {
            var (captureRawYaml, metadataRawYaml) = await backend.FetchCaptureDataAsync(metadata, cancellationToken);

            Directory.CreateDirectory(destinationDirectory);

            var fileName = Config.GetCaptureFileName(metadata.CaptureConditions.CaptureDateTime);
            var yamlPath = Path.Combine(destinationDirectory, fileName + ".yaml");
            var metaPath = Config.GetMetadataPath(yamlPath);

            await UniTask.WhenAll(
                File.WriteAllTextAsync(yamlPath, captureRawYaml, cancellationToken).AsUniTask(),
                File.WriteAllTextAsync(metaPath, metadataRawYaml, cancellationToken).AsUniTask());
        }

        /// <summary>
        /// Publishes this capture's tags to the shared vocabulary. Best-effort: the upload has already
        /// succeeded and the tags are already durable in metadata_raw_yaml and the tags column, so a
        /// failure here is logged and swallowed rather than reported as an upload failure.
        /// </summary>
        private static async UniTask RegisterTagCandidatesBestEffortAsync(IBackend backend,
            IReadOnlyList<string> normalizedTags, CancellationToken cancellationToken)
        {
            if (normalizedTags.Count == 0)
            {
                return;
            }

            try
            {
                await backend.RegisterTagCandidatesAsync(normalizedTags, cancellationToken);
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
    }
}
