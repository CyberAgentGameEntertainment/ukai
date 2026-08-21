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
 application_version, last_active_scene_name, action_count, duration, tags,
 capture_raw_yaml, metadata_raw_yaml, uploaded_at)
VALUES
(@device_unique_identifier, @capture_date_time, @title, @description, @device_model, @operating_system,
 @application_version, @last_active_scene_name, @action_count, @duration, @tags,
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
                BuildTagsParameter("tags", metadata.Tags),
                new("capture_raw_yaml", BigQueryDbType.String, captureRawYaml),
                new("metadata_raw_yaml", BigQueryDbType.String, metadataRawYaml),
            };

            return new QuerySpec(sql, parameters);
        }

        /// <summary>
        /// Builds a search over the latest row per identifier (ROW_NUMBER), case-insensitive partial match
        /// on title/description via CONTAINS_SUBSTR, AND-matching on <see cref="SearchQuery.Tags"/>. An
        /// empty query text short-circuits to "@query = ''". A null <see cref="SearchQuery.DeviceUniqueIdentifier"/>
        /// omits the device predicate; an empty <see cref="SearchQuery.Tags"/> omits the tags predicate.
        /// A null <see cref="SearchQuery.From"/>/<see cref="SearchQuery.To"/> omits that date bound; To is
        /// inclusive of its whole day (capture_date_time &lt; To+1day, a half-open upper bound with no
        /// 23:59:59.999 edge). Orders by capture_date_time descending.
        /// Projects only the columns this query needs (not SELECT *): capture_raw_yaml is deliberately
        /// excluded so a search does not scan the capture-body column of every row (see "Backend_ja.md").
        /// </summary>
        /// <remarks>
        /// The tag predicate sits outside the CTE, not inside it: filtering inside the CTE would compute
        /// ROW_NUMBER() over only tag-matching rows, so a superseded older row that carried the tag could
        /// incorrectly become row_number = 1 even though the latest row dropped it. tags must therefore
        /// join the CTE projection regardless of whether this particular search filters by tags.
        /// </remarks>
        internal static QuerySpec BuildSearchCaptureData(string captureDataTablePath, SearchQuery query)
        {
            var parameters = new List<BigQueryParameter> { new("query", BigQueryDbType.String, query.Text) };

            // Each optional predicate's SQL fragment and bound parameter are built together so they
            // can't drift apart (e.g. a fragment referencing @tags with no matching parameter added).
            var devicePredicate = string.Empty;
            if (query.DeviceUniqueIdentifier != null)
            {
                devicePredicate = "\n  AND device_unique_identifier = @device_unique_identifier";
                parameters.Add(new BigQueryParameter("device_unique_identifier", BigQueryDbType.String,
                    query.DeviceUniqueIdentifier));
            }

            var tagsPredicate = string.Empty;
            if (query.Tags.Count > 0)
            {
                tagsPredicate = "\n  AND (SELECT COUNT(*) FROM UNNEST(@tags) AS required_tag\n" +
                                "       WHERE required_tag IN UNNEST(latest.tags)) = ARRAY_LENGTH(@tags)";
                parameters.Add(BuildTagsParameter("tags", query.Tags));
            }

            var fromPredicate = string.Empty;
            if (query.From != null)
            {
                fromPredicate = "\n  AND capture_date_time >= @from_date_time";
                parameters.Add(new BigQueryParameter("from_date_time", BigQueryDbType.Timestamp,
                    BigQueryTimestamp.ToUtcMicroseconds(query.From.Value)));
            }

            var toPredicate = string.Empty;
            if (query.To != null)
            {
                toPredicate = "\n  AND capture_date_time < @to_date_time_exclusive";
                parameters.Add(new BigQueryParameter("to_date_time_exclusive", BigQueryDbType.Timestamp,
                    BigQueryTimestamp.ToUtcMicroseconds(query.To.Value.AddDays(1))));
            }

            var sql = $@"WITH latest AS (
  SELECT device_unique_identifier, capture_date_time, title, description, tags, metadata_raw_yaml,
    ROW_NUMBER() OVER (PARTITION BY device_unique_identifier, capture_date_time ORDER BY uploaded_at DESC) AS row_number
  FROM `{captureDataTablePath}`
)
SELECT metadata_raw_yaml
FROM latest
WHERE row_number = 1{devicePredicate}{fromPredicate}{toPredicate}
  AND (@query = '' OR CONTAINS_SUBSTR(COALESCE(title, ''), @query) OR CONTAINS_SUBSTR(COALESCE(description, ''), @query)){tagsPredicate}
ORDER BY capture_date_time DESC";

            return new QuerySpec(sql, parameters);
        }

        /// <summary>
        /// Builds a query for the distinct shared tag vocabulary, ordered ascending.
        /// </summary>
        internal static QuerySpec BuildFetchTagCandidates(string tagCandidatesTablePath)
        {
            var sql = $@"SELECT DISTINCT tag
FROM `{tagCandidatesTablePath}`
ORDER BY tag";

            return new QuerySpec(sql, Array.Empty<BigQueryParameter>());
        }

        /// <summary>
        /// Builds an INSERT that registers tags not already present in the shared vocabulary.
        /// </summary>
        /// <remarks>
        /// Best-effort size control only: BigQuery DML has no unique constraint, so two devices can
        /// insert the same new tag concurrently. Correctness is guaranteed by SELECT DISTINCT on the
        /// read side (<see cref="BuildFetchTagCandidates"/>), not by this guard. The unnested alias is
        /// "new_tag", not "tag": with "AS tag" the unqualified "tag" inside NOT EXISTS would resolve to
        /// the subquery's own "existing.tag", turning the guard into an always-true self-comparison.
        /// </remarks>
        internal static QuerySpec BuildInsertTagCandidates(string tagCandidatesTablePath,
            IReadOnlyList<string> tags)
        {
            var sql = $@"INSERT INTO `{tagCandidatesTablePath}` (tag, registered_at)
SELECT DISTINCT new_tag, CURRENT_TIMESTAMP()
FROM UNNEST(@tags) AS new_tag
WHERE NOT EXISTS (SELECT 1 FROM `{tagCandidatesTablePath}` AS existing WHERE existing.tag = new_tag)";

            var parameters = new List<BigQueryParameter> { BuildTagsParameter("tags", tags) };
            return new QuerySpec(sql, parameters);
        }

        /// <summary>
        /// Binds <paramref name="tags"/> as an ARRAY&lt;STRING&gt; parameter. <paramref name="tags"/> is
        /// expected already normalized (see <see cref="IBackend.UploadCaptureDataAsync"/> /
        /// <see cref="SearchQuery.Tags"/>); null is treated as an empty array so the SDK's ARRAY-parameter
        /// preconditions (non-null value; no null elements) hold, and ArrayElementType is set explicitly
        /// to bypass element-type inference so an empty array is safe client-side.
        /// </summary>
        private static BigQueryParameter BuildTagsParameter(string name, IReadOnlyList<string>? tags) =>
            new(name, BigQueryDbType.Array, tags ?? Array.Empty<string>()) { ArrayElementType = BigQueryDbType.String };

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
