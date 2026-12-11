// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.BigQuery.V2;
using Ukai.Datastore;
using UnityEngine;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// Default <see cref="IBackend"/> implementation backed by Google BigQuery
    /// (<c>Google.Cloud.BigQuery.V2</c>).
    /// </summary>
    public sealed class BigQueryBackend : IBackend
    {
        public const string DefaultDatasetId = "ukai";
        private const string CaptureDataTableId = "capture_data";
        private const string DeviceNamesTableId = "device_names";
        private const string TagCandidatesTableId = "tag_candidates";

        private readonly IQueryExecutor _queryExecutor;
        private readonly string _captureDataTablePath;
        private readonly string _deviceNamesTablePath;
        private readonly string _tagCandidatesTablePath;

        /// <summary>Wraps a pre-built client (custom endpoint, emulator, custom ICredential, etc.).</summary>
        public BigQueryBackend(BigQueryClient client, string datasetId = DefaultDatasetId)
            : this(new BigQueryClientQueryExecutor(client), client.ProjectId, datasetId)
        {
        }

        /// <summary>Creates a client from a credential (service account JSON, access token, ADC).</summary>
        public BigQueryBackend(string projectId, GoogleCredential credential, string datasetId = DefaultDatasetId)
            : this(BigQueryClient.Create(projectId, credential), datasetId)
        {
        }

        /// <summary>Creates a client that fetches/refreshes a short-lived access token via the provider on every request.</summary>
        public BigQueryBackend(string projectId, Func<CancellationToken, Awaitable<string>> accessTokenProvider,
            string datasetId = DefaultDatasetId)
            : this(new BigQueryClientBuilder
            {
                ProjectId = projectId,
                Credential = new AccessTokenProviderCredential(accessTokenProvider),
            }.Build(), datasetId)
        {
        }

        // Test seam. Production ctors delegate here after wrapping the client.
        internal BigQueryBackend(IQueryExecutor queryExecutor, string projectId, string datasetId)
        {
            _queryExecutor = queryExecutor;
            _captureDataTablePath = BigQuerySqlBuilder.BuildTablePath(projectId, datasetId, CaptureDataTableId);
            _deviceNamesTablePath = BigQuerySqlBuilder.BuildTablePath(projectId, datasetId, DeviceNamesTableId);
            _tagCandidatesTablePath = BigQuerySqlBuilder.BuildTablePath(projectId, datasetId, TagCandidatesTableId);
        }

        /// <inheritdoc/>
        public async Awaitable<IReadOnlyList<Metadata>> SearchAsync(SearchQuery query,
            CancellationToken cancellationToken = default)
        {
            var querySpec = BigQuerySqlBuilder.BuildSearchCaptureData(_captureDataTablePath, query);
            var rows = await _queryExecutor.ExecuteQueryAsync(querySpec, cancellationToken);
            var metadataList = new List<Metadata>(rows.Count);
            foreach (var row in rows)
            {
                metadataList.Add(MetadataYamlSerializer.Deserialize(row.GetString("metadata_raw_yaml")!));
            }

            return metadataList;
        }

        /// <inheritdoc/>
        public async Awaitable<IReadOnlyList<string>> FetchTagCandidatesAsync(
            CancellationToken cancellationToken = default)
        {
            var querySpec = BigQuerySqlBuilder.BuildFetchTagCandidates(_tagCandidatesTablePath);
            var rows = await _queryExecutor.ExecuteQueryAsync(querySpec, cancellationToken);
            var tags = new List<string>(rows.Count);
            foreach (var row in rows)
            {
                tags.Add(row.GetString("tag")!);
            }

            return tags;
        }

        /// <inheritdoc/>
        public async Awaitable RegisterTagCandidatesAsync(IReadOnlyList<string> tags,
            CancellationToken cancellationToken = default)
        {
            if (tags.Count == 0)
            {
                return;
            }

            var querySpec = BigQuerySqlBuilder.BuildInsertTagCandidates(_tagCandidatesTablePath, tags);
            await _queryExecutor.ExecuteQueryAsync(querySpec, cancellationToken);
        }

        /// <inheritdoc/>
        public async Awaitable DeleteAsync(Metadata metadata, CancellationToken cancellationToken = default)
        {
            var conditions = metadata.CaptureConditions;
            var querySpec = BigQuerySqlBuilder.BuildDeleteCaptureData(_captureDataTablePath,
                conditions.DeviceUniqueIdentifier, conditions.CaptureDateTime);
            await _queryExecutor.ExecuteQueryAsync(querySpec, cancellationToken);
        }

        /// <inheritdoc/>
        public async Awaitable<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>
            FetchDeviceNameMapAsync(CancellationToken cancellationToken = default)
        {
            var querySpec = BigQuerySqlBuilder.BuildFetchDeviceNames(_deviceNamesTablePath);
            var rows = await _queryExecutor.ExecuteQueryAsync(querySpec, cancellationToken);
            var deviceNames = new List<(string, string)>(rows.Count);
            foreach (var row in rows)
            {
                deviceNames.Add((row.GetString("device_unique_identifier")!, row.GetString("device_name")!));
            }

            return deviceNames;
        }

        /// <inheritdoc/>
        public async Awaitable RegisterDeviceNameAsync(string deviceName,
            CancellationToken cancellationToken = default)
        {
            var querySpec = BigQuerySqlBuilder.BuildInsertDeviceName(_deviceNamesTablePath,
                SystemInfo.deviceUniqueIdentifier, deviceName);
            await _queryExecutor.ExecuteQueryAsync(querySpec, cancellationToken);
        }

        /// <inheritdoc/>
        public async Awaitable UploadCaptureDataAsync(Metadata metadata, string metadataRawYaml,
            string? captureRawYaml, CancellationToken cancellationToken = default)
        {
            var querySpec = BigQuerySqlBuilder.BuildInsertCaptureData(_captureDataTablePath, metadata,
                metadataRawYaml, captureRawYaml);
            await _queryExecutor.ExecuteQueryAsync(querySpec, cancellationToken);
        }

        /// <inheritdoc/>
        public async Awaitable<(string CaptureRawYaml, string MetadataRawYaml)> FetchCaptureDataAsync(
            Metadata metadata, CancellationToken cancellationToken = default)
        {
            var conditions = metadata.CaptureConditions;
            var querySpec = BigQuerySqlBuilder.BuildFetchCaptureData(_captureDataTablePath,
                conditions.DeviceUniqueIdentifier, conditions.CaptureDateTime);
            var rows = await _queryExecutor.ExecuteQueryAsync(querySpec, cancellationToken);
            var row = rows[0];
            return (row.GetString("capture_raw_yaml")!, row.GetString("metadata_raw_yaml")!);
        }
    }
}
