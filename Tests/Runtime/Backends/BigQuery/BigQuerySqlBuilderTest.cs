// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Google.Cloud.BigQuery.V2;
using NUnit.Framework;
using Ukai.Datastore;
using Ukai.ReplayableActions;

namespace Ukai.Backends.BigQuery
{
    [TestFixture]
    public class BigQuerySqlBuilderTest
    {
        private const string TablePath = "my-project.ukai.capture_data";

        private static Metadata CreateMetadata()
        {
            return new Metadata
            {
                Title = "SENTINEL-TITLE-VALUE",
                CaptureConditions = new InitializeAction
                {
                    DeviceUniqueIdentifier = "device-1",
                    CaptureDateTime = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
                },
            };
        }

        // --- BuildTablePath ---

        [Test]
        public void BuildTablePath_ValidIdentifiers_ReturnsComposedPath()
        {
            var actual = BigQuerySqlBuilder.BuildTablePath("my-project", "ukai", "capture_data");

            Assert.That(actual, Is.EqualTo("my-project.ukai.capture_data"));
        }

        [TestCase("has`backtick")]
        [TestCase("has space")]
        [TestCase("has;semicolon")]
        [Category("Acceptance")]
        public void BuildTablePath_InvalidIdentifier_Throws(string identifier)
        {
            Assert.That(() => BigQuerySqlBuilder.BuildTablePath(identifier, "ukai", "capture_data"),
                Throws.TypeOf<Exception>());
        }

        // --- BuildInsertCaptureData ---

        [Test]
        [Category("Acceptance")]
        public void BuildInsertCaptureData_Always_ProducesInsertStatement()
        {
            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, CreateMetadata(), "metadata-yaml",
                "capture-yaml");

            Assert.That(spec.Sql, Does.Contain("INSERT"));
            Assert.That(spec.Sql, Does.Contain(TablePath));
        }

        [Test]
        public void BuildInsertCaptureData_Always_SetsUploadedAtToCurrentTimestamp()
        {
            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, CreateMetadata(), "metadata-yaml",
                "capture-yaml");

            Assert.That(spec.Sql, Does.Contain("uploaded_at"));
            Assert.That(spec.Sql, Does.Contain("CURRENT_TIMESTAMP()"));
        }

        [Test]
        public void BuildInsertCaptureData_WithCaptureRawYaml_BindsCaptureRawYamlParameter()
        {
            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, CreateMetadata(), "metadata-yaml",
                "capture-yaml-body");

            var parameter = spec.Parameters.Single(p => p.Name == "capture_raw_yaml");
            Assert.That(parameter.Value, Is.EqualTo("capture-yaml-body"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildInsertCaptureData_WithoutCaptureRawYaml_BindsTypedNullCaptureRawYamlParameter()
        {
            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, CreateMetadata(), "metadata-yaml", null);

            var parameter = spec.Parameters.Single(p => p.Name == "capture_raw_yaml");
            Assert.That(parameter.Type, Is.EqualTo(BigQueryDbType.String));
            Assert.That(parameter.Value, Is.Null);
        }

        [Test]
        [Category("Acceptance")]
        public void BuildInsertCaptureData_Always_BindsFieldValuesAsParameters()
        {
            var metadata = CreateMetadata();

            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, metadata, "metadata-yaml",
                "capture-yaml-body");

            Assert.That(spec.Sql, Does.Not.Contain(metadata.Title));
            Assert.That(spec.Parameters.Any(p => Equals(p.Value, metadata.Title)), Is.True);
        }

        [Test]
        [Category("Acceptance")]
        public void BuildInsertCaptureData_Always_IncludesTheTagsColumn()
        {
            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, CreateMetadata(), "metadata-yaml",
                "capture-yaml");

            Assert.That(spec.Sql, Does.Contain("tags"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildInsertCaptureData_MetadataWithTags_BindsTheTagsArrayParameter()
        {
            var metadata = CreateMetadata();
            metadata.Tags = new List<string> { "regression", "ios" };

            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, metadata, "metadata-yaml",
                "capture-yaml");

            var parameter = spec.Parameters.Single(p => p.Name == "tags");
            Assert.That(parameter.Type, Is.EqualTo(BigQueryDbType.Array));
            Assert.That(parameter.ArrayElementType, Is.EqualTo(BigQueryDbType.String));
            Assert.That(parameter.Value, Is.EqualTo(new[] { "regression", "ios" }));
        }

        private static readonly object?[] NullOrEmptyTagsSource =
        {
            null,
            Array.Empty<string>(),
        };

        [TestCaseSource(nameof(NullOrEmptyTagsSource))]
        public void BuildInsertCaptureData_MetadataWithoutTags_BindsAnEmptyTagsArrayParameter(string[]? tags)
        {
            var metadata = CreateMetadata();
            metadata.Tags = tags?.ToList();

            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, metadata, "metadata-yaml",
                "capture-yaml");

            var parameter = spec.Parameters.Single(p => p.Name == "tags");
            Assert.That(parameter.Type, Is.EqualTo(BigQueryDbType.Array));
            Assert.That(parameter.ArrayElementType, Is.EqualTo(BigQueryDbType.String));
            Assert.That(parameter.Value, Is.EqualTo(Array.Empty<string>()));
        }

        // --- BuildSearchCaptureData ---

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_SelectsLatestRowPerIdentifier()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery("keyword"));

            Assert.That(spec.Sql, Does.Contain("ROW_NUMBER"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_IncludesEmptyQueryShortCircuit()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery(""));

            Assert.That(spec.Sql, Does.Contain("@query = ''"));
            Assert.That(spec.Parameters.Any(p => p.Name == "query" && Equals(p.Value, "")), Is.True);
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_IncludesCaseInsensitivePartialMatch()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery("keyword"));

            Assert.That(spec.Sql, Does.Contain("CONTAINS_SUBSTR"));
            Assert.That(spec.Sql, Does.Contain("COALESCE(title"));
            Assert.That(spec.Sql, Does.Contain("COALESCE(description"));
        }

        [Test]
        public void BuildSearchCaptureData_NoDeviceFilter_OmitsDevicePredicate()
        {
            // Checks the absence of a device *filter* rather than the SQL text: the latest-row-per-identifier
            // ROW_NUMBER partition legitimately references device_unique_identifier even without a device filter.
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery("keyword"));

            Assert.That(spec.Parameters.Any(p => p.Name == "device_unique_identifier"), Is.False);
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_WithDeviceFilter_IncludesDevicePredicate()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery("keyword", "device-1"));

            Assert.That(spec.Sql, Does.Contain("device_unique_identifier"));
            Assert.That(spec.Parameters.Any(p => Equals(p.Value, "device-1")), Is.True);
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_OrdersByCaptureDateTimeDescending()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery("keyword"));

            Assert.That(spec.Sql, Does.Contain("ORDER BY"));
            Assert.That(spec.Sql, Does.Contain("capture_date_time"));
            Assert.That(spec.Sql, Does.Contain("DESC"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_OmitsWildcardProjection()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery("keyword"));

            Assert.That(spec.Sql, Does.Not.Contain("SELECT *"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_ProjectsExactColumnsInCte()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery("keyword"));

            // An exact literal match (rather than a per-column blocklist/allowlist) is the only way to prove
            // the CTE excludes every column it doesn't need: uploaded_at, for instance, legitimately appears
            // elsewhere in this SQL (inside the ROW_NUMBER OVER ORDER BY), so a Does.Not.Contain("uploaded_at")
            // check could never be added to a blocklist even though it must not be projected here. tags is
            // included here (unlike capture_raw_yaml) because the tag predicate must read latest.tags, so it
            // has to be projected by the CTE regardless of whether this particular search filters by tags.
            Assert.That(spec.Sql, Does.Contain(
                "SELECT device_unique_identifier, capture_date_time, title, description, tags, metadata_raw_yaml,\n"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_ProjectsOnlyMetadataRawYaml()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery("keyword"));

            Assert.That(spec.Sql, Does.Contain("\nSELECT metadata_raw_yaml\nFROM latest"));
        }

        [Test]
        public void BuildSearchCaptureData_NoTagsFilter_OmitsTheTagsPredicate()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery("keyword"));

            Assert.That(spec.Parameters.Any(p => p.Name == "tags"), Is.False);
            Assert.That(spec.Sql, Does.Not.Contain("UNNEST(@tags)"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_WithTagsFilter_RequiresEveryRequestedTag()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath,
                new SearchQuery("keyword", tags: new[] { "regression", "ios" }));

            // The tag predicate must count how many of the requested tags are found on the row and
            // compare that count against the total number of requested tags (AND semantics), not merely
            // check for any overlap (which would be OR semantics).
            Assert.That(spec.Sql, Does.Contain("UNNEST(@tags)"));
            Assert.That(spec.Sql, Does.Contain("ARRAY_LENGTH(@tags)"));
        }

        [Test]
        public void BuildSearchCaptureData_WithTagsFilter_BindsTheTagsAsAnArrayParameter()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath,
                new SearchQuery("keyword", tags: new[] { "regression", "ios" }));

            var parameter = spec.Parameters.Single(p => p.Name == "tags");
            Assert.That(parameter.Type, Is.EqualTo(BigQueryDbType.Array));
            Assert.That(parameter.ArrayElementType, Is.EqualTo(BigQueryDbType.String));
            Assert.That(parameter.Value, Is.EqualTo(new[] { "regression", "ios" }));
        }

        [Test]
        public void BuildSearchCaptureData_WithTagsFilter_DoesNotInlineTagValuesInSql()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath,
                new SearchQuery("keyword", tags: new[] { "sentinel-tag-value" }));

            Assert.That(spec.Sql, Does.Not.Contain("sentinel-tag-value"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_WithTagsFilter_AppliesTheTagPredicateOutsideTheLatestRowCte()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath,
                new SearchQuery("keyword", tags: new[] { "regression" }));

            var cteEndIndex = spec.Sql.IndexOf("SELECT metadata_raw_yaml", StringComparison.Ordinal);
            var tagPredicateIndex = spec.Sql.IndexOf("UNNEST(@tags)", StringComparison.Ordinal);
            Assert.That(cteEndIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(tagPredicateIndex, Is.GreaterThan(cteEndIndex),
                "the tag predicate must be in the outer query, after the latest-row CTE closes");
        }

        [Test]
        public void BuildSearchCaptureData_NoDateRangeFilter_OmitsTheDateRangePredicates()
        {
            // Checks the absence of range *comparisons* rather than the column name: capture_date_time
            // legitimately appears without a date filter (CTE projection, ROW_NUMBER partition, ORDER BY).
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, new SearchQuery("keyword"));

            Assert.That(spec.Parameters.Any(p => p.Name == "from_date_time"), Is.False, "from parameter");
            Assert.That(spec.Parameters.Any(p => p.Name == "to_date_time_exclusive"), Is.False, "to parameter");
            Assert.That(spec.Sql, Does.Not.Contain("capture_date_time >="), "lower-bound comparison");
            Assert.That(spec.Sql, Does.Not.Contain("capture_date_time <"), "upper-bound comparison");
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_WithFromDate_FiltersFromTheStartOfThatDay()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath,
                new SearchQuery("keyword", from: new DateTime(2026, 1, 2)));

            Assert.That(spec.Sql, Does.Contain("capture_date_time >= @from_date_time"), "SQL predicate");
            var cteEndIndex = spec.Sql.IndexOf("SELECT metadata_raw_yaml", StringComparison.Ordinal);
            var predicateIndex = spec.Sql.IndexOf("capture_date_time >= @from_date_time", StringComparison.Ordinal);
            Assert.That(predicateIndex, Is.GreaterThan(cteEndIndex),
                "the from predicate must be in the outer WHERE, after the latest-row CTE closes");
            var parameter = spec.Parameters.Single(p => p.Name == "from_date_time");
            Assert.That(parameter.Type, Is.EqualTo(BigQueryDbType.Timestamp), "parameter type");
            Assert.That(parameter.Value, Is.EqualTo(BigQueryTimestamp.ToUtcMicroseconds(new DateTime(2026, 1, 2))),
                "parameter value must be the start of that (local) day");
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_WithToDate_FiltersUpToTheEndOfThatDay()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath,
                new SearchQuery("keyword", to: new DateTime(2026, 1, 2)));

            // The exclusive upper bound is the start of the *next* day, so the whole to-day is included
            // without a 23:59:59.999 edge.
            Assert.That(spec.Sql, Does.Contain("capture_date_time < @to_date_time_exclusive"), "SQL predicate");
            var cteEndIndex = spec.Sql.IndexOf("SELECT metadata_raw_yaml", StringComparison.Ordinal);
            var predicateIndex = spec.Sql.IndexOf("capture_date_time < @to_date_time_exclusive",
                StringComparison.Ordinal);
            Assert.That(predicateIndex, Is.GreaterThan(cteEndIndex),
                "the to predicate must be in the outer WHERE, after the latest-row CTE closes");
            var parameter = spec.Parameters.Single(p => p.Name == "to_date_time_exclusive");
            Assert.That(parameter.Type, Is.EqualTo(BigQueryDbType.Timestamp), "parameter type");
            Assert.That(parameter.Value, Is.EqualTo(BigQueryTimestamp.ToUtcMicroseconds(new DateTime(2026, 1, 3))),
                "parameter value must be the start of the day after the to-date");
        }

        // --- BuildFetchCaptureData ---

        [Test]
        public void BuildFetchCaptureData_Always_SelectsMetadataRawYamlFromLatestRow()
        {
            var spec = BigQuerySqlBuilder.BuildFetchCaptureData(TablePath, "device-1", new DateTime(2026, 1, 1));

            Assert.That(spec.Sql, Does.Contain("metadata_raw_yaml"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildFetchCaptureData_Always_SelectsCaptureRawYamlFromLatestNonNullRow()
        {
            var spec = BigQuerySqlBuilder.BuildFetchCaptureData(TablePath, "device-1", new DateTime(2026, 1, 1));

            Assert.That(spec.Sql, Does.Contain("capture_raw_yaml"));
            Assert.That(spec.Sql, Does.Contain("IS NOT NULL"));
        }

        [Test]
        public void BuildFetchCaptureData_Always_BindsIdentifierParameters()
        {
            const string deviceUniqueIdentifier = "device-xyz";
            var captureDateTime = new DateTime(2026, 1, 1);

            var spec = BigQuerySqlBuilder.BuildFetchCaptureData(TablePath, deviceUniqueIdentifier, captureDateTime);

            Assert.That(spec.Sql, Does.Not.Contain(deviceUniqueIdentifier));
            Assert.That(spec.Parameters.Any(p => Equals(p.Value, deviceUniqueIdentifier)), Is.True);
        }

        // --- BuildDeleteCaptureData ---

        [Test]
        [Category("Acceptance")]
        public void BuildDeleteCaptureData_Always_ProducesDeleteForIdentifier()
        {
            var spec = BigQuerySqlBuilder.BuildDeleteCaptureData(TablePath, "device-1", new DateTime(2026, 1, 1));

            Assert.That(spec.Sql, Does.Contain("DELETE"));
            Assert.That(spec.Parameters.Any(p => Equals(p.Value, "device-1")), Is.True);
        }

        // --- BuildFetchDeviceNames ---

        [Test]
        [Category("Acceptance")]
        public void BuildFetchDeviceNames_Always_SelectsLatestNamePerDevice()
        {
            var spec = BigQuerySqlBuilder.BuildFetchDeviceNames(TablePath);

            Assert.That(spec.Sql, Does.Contain("ROW_NUMBER"));
            Assert.That(spec.Sql, Does.Contain("updated_at"));
            Assert.That(spec.Sql, Does.Contain("DESC"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildFetchDeviceNames_Always_OmitsWildcardProjection()
        {
            var spec = BigQuerySqlBuilder.BuildFetchDeviceNames(TablePath);

            Assert.That(spec.Sql, Does.Not.Contain("SELECT *"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildFetchDeviceNames_Always_ProjectsExactColumnsInCte()
        {
            var spec = BigQuerySqlBuilder.BuildFetchDeviceNames(TablePath);

            Assert.That(spec.Sql, Does.Contain("SELECT device_unique_identifier, device_name,\n"));
        }

        // --- BuildInsertDeviceName ---

        [Test]
        [Category("Acceptance")]
        public void BuildInsertDeviceName_Always_ProducesInsertWithParameters()
        {
            var spec = BigQuerySqlBuilder.BuildInsertDeviceName(TablePath, "device-1", "Alice");

            Assert.That(spec.Sql, Does.Contain("INSERT"));
            Assert.That(spec.Parameters.Any(p => Equals(p.Value, "device-1")), Is.True);
            Assert.That(spec.Parameters.Any(p => Equals(p.Value, "Alice")), Is.True);
        }

        // --- BuildFetchTagCandidates ---

        private const string TagCandidatesTablePath = "my-project.ukai.tag_candidates";

        [Test]
        [Category("Acceptance")]
        public void BuildFetchTagCandidates_Always_ProjectsExactColumns()
        {
            var spec = BigQuerySqlBuilder.BuildFetchTagCandidates(TagCandidatesTablePath);

            Assert.That(spec.Sql, Does.Contain("SELECT DISTINCT tag"));
        }

        [Test]
        public void BuildFetchTagCandidates_Always_TargetsTheTagCandidatesTable()
        {
            var spec = BigQuerySqlBuilder.BuildFetchTagCandidates(TagCandidatesTablePath);

            Assert.That(spec.Sql, Does.Contain(TagCandidatesTablePath));
        }

        [Test]
        public void BuildFetchTagCandidates_Always_OrdersByTagAscending()
        {
            var spec = BigQuerySqlBuilder.BuildFetchTagCandidates(TagCandidatesTablePath);

            Assert.That(spec.Sql, Does.Contain("ORDER BY tag"));
            Assert.That(spec.Sql, Does.Not.Contain("DESC"));
        }

        // --- BuildInsertTagCandidates ---

        [Test]
        [Category("Acceptance")]
        public void BuildInsertTagCandidates_Always_ProducesAnInsertIntoTheTagCandidatesTable()
        {
            var spec = BigQuerySqlBuilder.BuildInsertTagCandidates(TagCandidatesTablePath, new[] { "regression" });

            Assert.That(spec.Sql, Does.Contain("INSERT"));
            Assert.That(spec.Sql, Does.Contain(TagCandidatesTablePath));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildInsertTagCandidates_Always_SkipsTagsAlreadyPresentInTheTable()
        {
            var spec = BigQuerySqlBuilder.BuildInsertTagCandidates(TagCandidatesTablePath, new[] { "regression" });

            Assert.That(spec.Sql, Does.Contain("NOT EXISTS"));
            Assert.That(spec.Sql, Does.Contain(TagCandidatesTablePath));
        }

        [Test]
        public void BuildInsertTagCandidates_Always_DeduplicatesTheSuppliedTags()
        {
            var spec = BigQuerySqlBuilder.BuildInsertTagCandidates(TagCandidatesTablePath, new[] { "regression" });

            Assert.That(spec.Sql, Does.Contain("SELECT DISTINCT"));
        }

        [Test]
        public void BuildInsertTagCandidates_Always_AliasesTheUnnestedValueDistinctlyFromTheTagColumn()
        {
            var spec = BigQuerySqlBuilder.BuildInsertTagCandidates(TagCandidatesTablePath, new[] { "regression" });

            // "AS tag" would make the unqualified "tag" inside NOT EXISTS resolve to the NOT EXISTS
            // subquery's own "existing.tag", turning the guard into a self-comparison that always holds.
            Assert.That(spec.Sql, Does.Not.Contain("AS tag "));
            Assert.That(spec.Sql, Does.Not.Contain("AS tag\n"));
        }

        [Test]
        public void BuildInsertTagCandidates_Always_BindsTagValuesAsParameters()
        {
            var spec = BigQuerySqlBuilder.BuildInsertTagCandidates(TagCandidatesTablePath,
                new[] { "sentinel-tag-value" });

            Assert.That(spec.Sql, Does.Not.Contain("sentinel-tag-value"));
            var parameter = spec.Parameters.Single(p => p.Name == "tags");
            Assert.That(parameter.Type, Is.EqualTo(BigQueryDbType.Array));
            Assert.That(parameter.ArrayElementType, Is.EqualTo(BigQueryDbType.String));
            Assert.That(parameter.Value, Is.EqualTo(new[] { "sentinel-tag-value" }));
        }

        [Test]
        public void BuildInsertTagCandidates_Always_RecordsTheRegistrationTimestamp()
        {
            var spec = BigQuerySqlBuilder.BuildInsertTagCandidates(TagCandidatesTablePath, new[] { "regression" });

            Assert.That(spec.Sql, Does.Contain("registered_at"));
            Assert.That(spec.Sql, Does.Contain("CURRENT_TIMESTAMP()"));
        }
    }
}
