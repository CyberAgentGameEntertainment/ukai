// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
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

        // Scopes an assertion to the "latest" CTE's SELECT list, excluding the PARTITION BY clause
        // (which legitimately repeats some of the same column names) and the outer query that follows.
        // Relies on both BuildSearchCaptureData and BuildFetchDeviceNames opening with
        // "WITH latest AS (\n  SELECT ..." followed by "ROW_NUMBER() OVER (...)".
        private static string ExtractCteProjection(string sql)
        {
            var start = sql.IndexOf("SELECT ", StringComparison.Ordinal) + "SELECT ".Length;
            var end = sql.IndexOf("ROW_NUMBER", StringComparison.Ordinal);
            return sql[start..end];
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
            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, CreateMetadata(), "metadata-yaml", "capture-yaml");

            Assert.That(spec.Sql, Does.Contain("INSERT"));
            Assert.That(spec.Sql, Does.Contain(TablePath));
        }

        [Test]
        public void BuildInsertCaptureData_Always_SetsUploadedAtToCurrentTimestamp()
        {
            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, CreateMetadata(), "metadata-yaml", "capture-yaml");

            Assert.That(spec.Sql, Does.Contain("uploaded_at"));
            Assert.That(spec.Sql, Does.Contain("CURRENT_TIMESTAMP()"));
        }

        [Test]
        public void BuildInsertCaptureData_WithCaptureRawYaml_BindsCaptureRawYamlParameter()
        {
            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, CreateMetadata(), "metadata-yaml", "capture-yaml-body");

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

            var spec = BigQuerySqlBuilder.BuildInsertCaptureData(TablePath, metadata, "metadata-yaml", "capture-yaml-body");

            Assert.That(spec.Sql, Does.Not.Contain(metadata.Title));
            Assert.That(spec.Parameters.Any(p => Equals(p.Value, metadata.Title)), Is.True);
        }

        // --- BuildSearchCaptureData ---

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_SelectsLatestRowPerIdentifier()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", null);

            Assert.That(spec.Sql, Does.Contain("ROW_NUMBER"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_IncludesEmptyQueryShortCircuit()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "", null);

            Assert.That(spec.Sql, Does.Contain("@query = ''"));
            Assert.That(spec.Parameters.Any(p => p.Name == "query" && Equals(p.Value, "")), Is.True);
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_IncludesCaseInsensitivePartialMatch()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", null);

            Assert.That(spec.Sql, Does.Contain("CONTAINS_SUBSTR"));
            Assert.That(spec.Sql, Does.Contain("COALESCE(title"));
            Assert.That(spec.Sql, Does.Contain("COALESCE(description"));
        }

        [Test]
        public void BuildSearchCaptureData_NoDeviceFilter_OmitsDevicePredicate()
        {
            // Checks the absence of a device *filter* rather than the SQL text: the latest-row-per-identifier
            // ROW_NUMBER partition legitimately references device_unique_identifier even without a device filter.
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", null);

            Assert.That(spec.Parameters.Any(p => p.Name == "device_unique_identifier"), Is.False);
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_WithDeviceFilter_IncludesDevicePredicate()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", "device-1");

            Assert.That(spec.Sql, Does.Contain("device_unique_identifier"));
            Assert.That(spec.Parameters.Any(p => Equals(p.Value, "device-1")), Is.True);
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_OrdersByCaptureDateTimeDescending()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", null);

            Assert.That(spec.Sql, Does.Contain("ORDER BY"));
            Assert.That(spec.Sql, Does.Contain("capture_date_time"));
            Assert.That(spec.Sql, Does.Contain("DESC"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_OmitsWildcardProjection()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", null);

            Assert.That(spec.Sql, Does.Not.Contain("SELECT *"));
        }

        [TestCase("capture_raw_yaml")]
        [TestCase("screenshots_archive_uri")]
        [TestCase("last_screenshot_uri")]
        [TestCase("device_model")]
        [TestCase("operating_system")]
        [TestCase("application_version")]
        [TestCase("last_active_scene_name")]
        [TestCase("action_count")]
        [TestCase("duration")]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_OmitsColumnsUnusedBySearch(string column)
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", null);

            Assert.That(spec.Sql, Does.Not.Contain(column));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_ProjectsOnlyMetadataRawYaml()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", null);

            Assert.That(spec.Sql, Does.Contain("\nSELECT metadata_raw_yaml\nFROM latest"));
        }

        [TestCase("device_unique_identifier")]
        [TestCase("capture_date_time")]
        [TestCase("title")]
        [TestCase("description")]
        [TestCase("metadata_raw_yaml")]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_ProjectsColumnsRequiredByOuterQuery(string column)
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", null);

            Assert.That(ExtractCteProjection(spec.Sql), Does.Contain(column));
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

        [TestCase("device_unique_identifier")]
        [TestCase("device_name")]
        public void BuildFetchDeviceNames_Always_ProjectsColumnsRequiredByOuterQuery(string column)
        {
            var spec = BigQuerySqlBuilder.BuildFetchDeviceNames(TablePath);

            Assert.That(ExtractCteProjection(spec.Sql), Does.Contain(column));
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
    }
}
