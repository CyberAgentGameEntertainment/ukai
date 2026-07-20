// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.BigQuery.V2;
using Ukai.Datastore;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// Default <see cref="IBackend"/> implementation backed by Google BigQuery
    /// (<c>Google.Cloud.BigQuery.V2</c>).
    /// </summary>
    public sealed class BigQueryBackend : BackendBase
    {
        public const string DefaultDatasetId = "ukai";

        /// <summary>Wraps a pre-built client (custom endpoint, emulator, custom ICredential, etc.).</summary>
        public BigQueryBackend(BigQueryClient client, string datasetId = DefaultDatasetId)
        {
        }

        /// <summary>Creates a client from a credential (service account JSON, access token, ADC).</summary>
        public BigQueryBackend(string projectId, GoogleCredential credential, string datasetId = DefaultDatasetId)
        {
        }

        /// <summary>Creates a client that fetches/refreshes a short-lived access token via the provider on every request.</summary>
        public BigQueryBackend(string projectId, Func<CancellationToken, UniTask<string>> accessTokenProvider,
            string datasetId = DefaultDatasetId)
        {
        }

        // Test seam. Production ctors delegate here after wrapping the client.
        internal BigQueryBackend(IQueryExecutor queryExecutor, string projectId, string datasetId)
        {
        }

        /// <inheritdoc/>
        public override UniTask<IReadOnlyList<Metadata>> SearchAsync(string query,
            string? deviceUniqueIdentifier = null, CancellationToken cancellationToken = default) =>
            UniTask.FromResult<IReadOnlyList<Metadata>>(null!);

        /// <inheritdoc/>
        public override UniTask DeleteAsync(Metadata metadata, CancellationToken cancellationToken = default) =>
            UniTask.CompletedTask;

        /// <inheritdoc/>
        public override UniTask<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>
            FetchDeviceNameMapAsync(CancellationToken cancellationToken = default) =>
            UniTask.FromResult<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>(null!);

        /// <inheritdoc/>
        // Identifier is stamped with SystemInfo.deviceUniqueIdentifier.
        public override UniTask RegisterDeviceNameAsync(string deviceName,
            CancellationToken cancellationToken = default) => UniTask.CompletedTask;

        /// <inheritdoc/>
        protected override UniTask UploadCaptureDataAsync(Metadata metadata, string metadataYaml,
            string? captureYaml, CancellationToken cancellationToken) => UniTask.CompletedTask;

        /// <inheritdoc/>
        protected override UniTask<(string CaptureYaml, string MetadataYaml)> FetchCaptureDataAsync(
            Metadata metadata, CancellationToken cancellationToken) =>
            UniTask.FromResult<(string CaptureYaml, string MetadataYaml)>(default);
    }
}
