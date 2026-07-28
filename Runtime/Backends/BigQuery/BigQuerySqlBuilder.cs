// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Google.Cloud.BigQuery.V2;
using Ukai.Datastore;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// Builds parameterized SQL for <see cref="BigQueryBackend"/>. Pure: no network or Unity API access.
    /// </summary>
    internal static class BigQuerySqlBuilder
    {
        private static readonly Regex ValidIdentifierPattern = new(@"^[A-Za-z0-9_\-]+$", RegexOptions.Compiled);

        /// <summary>
        /// Validates identifiers (alphanumeric/underscore/hyphen only, backticks rejected) and
        /// returns "project.dataset.table".
        /// </summary>
        internal static string BuildTablePath(string projectId, string datasetId, string tableId)
        {
            ValidateIdentifier(projectId);
            ValidateIdentifier(datasetId);
            ValidateIdentifier(tableId);
            return $"{projectId}.{datasetId}.{tableId}";
        }

        /// <summary>
        /// Builds an INSERT into the capture-data table, setting uploaded_at = CURRENT_TIMESTAMP().
        /// When <paramref name="captureRawYaml"/> is null, capture_raw_yaml is bound as a typed-null String parameter.
        /// </summary>
        internal static QuerySpec BuildInsertCaptureData(string captureDataTablePath, Metadata metadata,
            string metadataRawYaml, string? captureRawYaml)
        {
            var conditions = metadata.CaptureConditions;
            var sql = $@"INSERT INTO `{captureDataTablePath}`
(device_unique_identifier, capture_date_time, title, description, device_model, operating_system,
 application_version, last_active_scene_name, action_count, duration,
 capture_raw_yaml, metadata_raw_yaml, uploaded_at)
VALUES
(@device_unique_identifier, @capture_date_time, @title, @description, @device_model, @operating_system,
 @application_version, @last_active_scene_name, @action_count, @duration,
 @capture_raw_yaml, @metadata_raw_yaml, CURRENT_TIMESTAMP())";

            var parameters = new List<BigQueryParameter>
            {
                new("device_unique_identifier", BigQueryDbType.String, conditions.DeviceUniqueIdentifier),
                new("capture_date_time", BigQueryDbType.Timestamp,
                    BigQueryTimestamp.ToUtcMicroseconds(conditions.CaptureDateTime)),
                new("title", BigQueryDbType.String, metadata.Title),
                new("description", BigQueryDbType.String, metadata.Description),
                new("device_model", BigQueryDbType.String, conditions.DeviceModel),
                new("operating_system", BigQueryDbType.String, conditions.OperatingSystem),
                new("application_version", BigQueryDbType.String, conditions.ApplicationVersion),
                new("last_active_scene_name", BigQueryDbType.String, metadata.LastActiveSceneName),
                new("action_count", BigQueryDbType.Int64, (long)metadata.ActionCount),
                new("duration", BigQueryDbType.Float64, (double)metadata.Duration),
                new("capture_raw_yaml", BigQueryDbType.String, captureRawYaml),
                new("metadata_raw_yaml", BigQueryDbType.String, metadataRawYaml),
            };

            return new QuerySpec(sql, parameters);
        }

        /// <summary>
        /// Builds a search over the latest row per identifier (ROW_NUMBER), case-insensitive partial match
        /// on title/description via CONTAINS_SUBSTR. An empty query text short-circuits to "@query = ''".
        /// A null <see cref="SearchQuery.DeviceUniqueIdentifier"/> omits the device predicate. Orders by
        /// capture_date_time descending.
        /// Projects only the columns this query needs (not SELECT *): capture_raw_yaml is deliberately
        /// excluded so a search does not scan the capture-body column of every row (see "Backend_ja.md").
        /// </summary>
        /// <remarks>
        /// Tag filtering (<see cref="SearchQuery.Tags"/>) is not yet implemented (Step 3): the tags
        /// column is not projected and no tag predicate is applied.
        /// </remarks>
        internal static QuerySpec BuildSearchCaptureData(string captureDataTablePath, SearchQuery query)
        {
            var deviceUniqueIdentifier = query.DeviceUniqueIdentifier;
            var devicePredicate = deviceUniqueIdentifier != null
                ? "\n  AND device_unique_identifier = @device_unique_identifier"
                : string.Empty;

            var sql = $@"WITH latest AS (
  SELECT device_unique_identifier, capture_date_time, title, description, metadata_raw_yaml,
    ROW_NUMBER() OVER (PARTITION BY device_unique_identifier, capture_date_time ORDER BY uploaded_at DESC) AS row_number
  FROM `{captureDataTablePath}`
)
SELECT metadata_raw_yaml
FROM latest
WHERE row_number = 1{devicePredicate}
  AND (@query = '' OR CONTAINS_SUBSTR(COALESCE(title, ''), @query) OR CONTAINS_SUBSTR(COALESCE(description, ''), @query))
ORDER BY capture_date_time DESC";

            var parameters = new List<BigQueryParameter> { new("query", BigQueryDbType.String, query.Text) };
            if (deviceUniqueIdentifier != null)
            {
                parameters.Add(new BigQueryParameter("device_unique_identifier", BigQueryDbType.String,
                    deviceUniqueIdentifier));
            }

            return new QuerySpec(sql, parameters);
        }

        /// <summary>
        /// Builds a query for the distinct shared tag vocabulary, ordered ascending.
        /// </summary>
        /// <remarks>Not yet implemented (Step 3).</remarks>
        internal static QuerySpec BuildFetchTagCandidates(string tagCandidatesTablePath) =>
            new(string.Empty, Array.Empty<BigQueryParameter>());

        /// <summary>
        /// Builds an INSERT that registers tags not already present in the shared vocabulary.
        /// </summary>
        /// <remarks>Not yet implemented (Step 3).</remarks>
        internal static QuerySpec BuildInsertTagCandidates(string tagCandidatesTablePath,
            IReadOnlyList<string> tags) =>
            new(string.Empty, Array.Empty<BigQueryParameter>());

        /// <summary>
        /// Builds a single query that fetches the latest metadata_raw_yaml and the latest non-null capture_raw_yaml.
        /// </summary>
        internal static QuerySpec BuildFetchCaptureData(string captureDataTablePath,
            string deviceUniqueIdentifier, DateTime captureDateTime)
        {
            var sql = $@"SELECT
  (SELECT metadata_raw_yaml FROM `{captureDataTablePath}`
    WHERE device_unique_identifier = @device_unique_identifier AND capture_date_time = @capture_date_time
    ORDER BY uploaded_at DESC LIMIT 1) AS metadata_raw_yaml,
  (SELECT capture_raw_yaml FROM `{captureDataTablePath}`
    WHERE device_unique_identifier = @device_unique_identifier AND capture_date_time = @capture_date_time
      AND capture_raw_yaml IS NOT NULL
    ORDER BY uploaded_at DESC LIMIT 1) AS capture_raw_yaml";

            return new QuerySpec(sql, BuildIdentifierParameters(deviceUniqueIdentifier, captureDateTime));
        }

        /// <summary>
        /// Builds a DELETE for all rows of the given identifier. Zero affected rows is treated as success.
        /// </summary>
        internal static QuerySpec BuildDeleteCaptureData(string captureDataTablePath,
            string deviceUniqueIdentifier, DateTime captureDateTime)
        {
            var sql = $@"DELETE FROM `{captureDataTablePath}`
WHERE device_unique_identifier = @device_unique_identifier
  AND capture_date_time = @capture_date_time";

            return new QuerySpec(sql, BuildIdentifierParameters(deviceUniqueIdentifier, captureDateTime));
        }

        /// <summary>
        /// Builds the (device_unique_identifier, capture_date_time) parameter pair shared by every
        /// query keyed on a single capture row.
        /// </summary>
        private static List<BigQueryParameter> BuildIdentifierParameters(string deviceUniqueIdentifier,
            DateTime captureDateTime) =>
            new()
            {
                new("device_unique_identifier", BigQueryDbType.String, deviceUniqueIdentifier),
                new("capture_date_time", BigQueryDbType.Timestamp,
                    BigQueryTimestamp.ToUtcMicroseconds(captureDateTime)),
            };

        /// <summary>
        /// Builds a query for the latest device_name per identifier (ordered by updated_at descending).
        /// </summary>
        internal static QuerySpec BuildFetchDeviceNames(string deviceNamesTablePath)
        {
            var sql = $@"WITH latest AS (
  SELECT device_unique_identifier, device_name,
    ROW_NUMBER() OVER (PARTITION BY device_unique_identifier ORDER BY updated_at DESC) AS row_number
  FROM `{deviceNamesTablePath}`
)
SELECT device_unique_identifier, device_name
FROM latest
WHERE row_number = 1";

            return new QuerySpec(sql, Array.Empty<BigQueryParameter>());
        }

        /// <summary>
        /// Builds an INSERT into the device-names table.
        /// </summary>
        internal static QuerySpec BuildInsertDeviceName(string deviceNamesTablePath,
            string deviceUniqueIdentifier, string deviceName)
        {
            var sql = $@"INSERT INTO `{deviceNamesTablePath}` (device_unique_identifier, device_name, updated_at)
VALUES (@device_unique_identifier, @device_name, CURRENT_TIMESTAMP())";

            var parameters = new List<BigQueryParameter>
            {
                new("device_unique_identifier", BigQueryDbType.String, deviceUniqueIdentifier),
                new("device_name", BigQueryDbType.String, deviceName),
            };

            return new QuerySpec(sql, parameters);
        }

        private static void ValidateIdentifier(string identifier)
        {
            if (!ValidIdentifierPattern.IsMatch(identifier))
            {
                throw new Exception($"Invalid BigQuery identifier: '{identifier}'");
            }
        }
    }
}
