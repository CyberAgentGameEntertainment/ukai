// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using Ukai.Datastore;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// Builds parameterized SQL for <see cref="BigQueryBackend"/>. Pure: no network or Unity API access.
    /// </summary>
    internal static class BigQuerySqlBuilder
    {
        /// <summary>
        /// Validates identifiers (alphanumeric/underscore/hyphen only, backticks rejected) and
        /// returns "project.dataset.table".
        /// </summary>
        internal static string BuildTablePath(string projectId, string datasetId, string tableId) => null!;

        /// <summary>
        /// Builds an INSERT into the capture-data table, setting uploaded_at = CURRENT_TIMESTAMP().
        /// When <paramref name="captureYaml"/> is null, capture_yaml is bound as a typed-null String parameter.
        /// </summary>
        internal static QuerySpec BuildInsertCaptureData(string captureDataTablePath, Metadata metadata,
            string metadataYaml, string? captureYaml) => default;

        /// <summary>
        /// Builds a search over the latest row per identifier (ROW_NUMBER), case-insensitive partial match
        /// on title/description via CONTAINS_SUBSTR. An empty query short-circuits to "@query = ''".
        /// A null <paramref name="deviceUniqueIdentifier"/> omits the device predicate. Orders by
        /// capture_date_time descending.
        /// </summary>
        internal static QuerySpec BuildSearchCaptureData(string captureDataTablePath, string query,
            string? deviceUniqueIdentifier) => default;

        /// <summary>
        /// Builds a single query that fetches the latest metadata_yaml and the latest non-null capture_yaml.
        /// </summary>
        internal static QuerySpec BuildFetchCaptureData(string captureDataTablePath,
            string deviceUniqueIdentifier, DateTime captureDateTime) => default;

        /// <summary>
        /// Builds a DELETE for all rows of the given identifier. Zero affected rows is treated as success.
        /// </summary>
        internal static QuerySpec BuildDeleteCaptureData(string captureDataTablePath,
            string deviceUniqueIdentifier, DateTime captureDateTime) => default;

        /// <summary>
        /// Builds a query for the latest device_name per identifier (ordered by updated_at descending).
        /// </summary>
        internal static QuerySpec BuildFetchDeviceNames(string deviceNamesTablePath) => default;

        /// <summary>
        /// Builds an INSERT into the device-names table.
        /// </summary>
        internal static QuerySpec BuildInsertDeviceName(string deviceNamesTablePath,
            string deviceUniqueIdentifier, string deviceName) => default;
    }
}
