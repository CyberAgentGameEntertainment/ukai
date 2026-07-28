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

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_ProjectsExactColumnsInCte()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", null);

            // An exact literal match (rather than a per-column blocklist/allowlist) is the only way to prove
            // the CTE excludes every column it doesn't need: uploaded_at, for instance, legitimately appears
            // elsewhere in this SQL (inside the ROW_NUMBER OVER ORDER BY), so a Does.Not.Contain("uploaded_at")
            // check could never be added to a blocklist even though it must not be projected here.
            Assert.That(spec.Sql, Does.Contain(
                "SELECT device_unique_identifier, capture_date_time, title, description, metadata_raw_yaml,\n"));
        }

        [Test]
        [Category("Acceptance")]
        public void BuildSearchCaptureData_Always_ProjectsOnlyMetadataRawYaml()
        {
            var spec = BigQuerySqlBuilder.BuildSearchCaptureData(TablePath, "keyword", null);

            Assert.That(spec.Sql, Does.Contain("\nSELECT metadata_raw_yaml\nFROM latest"));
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
    }
}
