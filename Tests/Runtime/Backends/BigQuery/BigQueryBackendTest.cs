// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.Backends.BigQuery.TestDoubles;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using UnityEngine;

namespace Ukai.Backends.BigQuery
{
    [TestFixture]
    public class BigQueryBackendTest
    {
        private const string ProjectId = "test-project";
        private const string DatasetId = "ukai_test";

        private static BigQueryBackend CreateSystemUnderTest(FakeQueryExecutor executor) =>
            new(executor, ProjectId, DatasetId);

        private static string CreateTempDirectory()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ukai-bigquery-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        [Test]
        [Category("Acceptance")]
        public async Task SearchAsync_ExecutorReturnsRows_ReturnsMetadataList()
        {
            var executor = new FakeQueryExecutor
            {
                Result = new[]
                {
                    new QueryResultRow(new Dictionary<string, object?> { ["metadata_raw_yaml"] = "title: Found Capture\n" }),
                },
            };
            var sut = CreateSystemUnderTest(executor);

            var result = await sut.SearchAsync("keyword");

            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(result[0].Title, Is.EqualTo("Found Capture"));
        }

        [Test]
        [Category("Acceptance")]
        public void DeleteAsync_ExecutorReturnsNoRows_CompletesSuccessfully()
        {
            var executor = new FakeQueryExecutor { Result = Array.Empty<QueryResultRow>() };
            var sut = CreateSystemUnderTest(executor);
            var metadata = new Metadata
            {
                CaptureConditions = new InitializeAction
                {
                    DeviceUniqueIdentifier = "device-1",
                    CaptureDateTime = new DateTime(2026, 1, 1),
                },
            };

            Assert.DoesNotThrowAsync(async () => await sut.DeleteAsync(metadata));

            Assert.That(executor.WasCalled, Is.True, "DeleteAsync should issue a DELETE query to the executor");
        }

        [Test]
        public async Task FetchDeviceNameMapAsync_ExecutorReturnsRows_ReturnsDeviceNameTuples()
        {
            var executor = new FakeQueryExecutor
            {
                Result = new[]
                {
                    new QueryResultRow(new Dictionary<string, object?>
                    {
                        ["device_unique_identifier"] = "device-1",
                        ["device_name"] = "Alice",
                    }),
                },
            };
            var sut = CreateSystemUnderTest(executor);

            var result = await sut.FetchDeviceNameMapAsync();

            Assert.That(result, Is.EquivalentTo(new[] { ("device-1", "Alice") }));
        }

        [Test]
        [Category("Acceptance")]
        public async Task RegisterDeviceNameAsync_Always_IncludesOwnDeviceIdentifier()
        {
            var executor = new FakeQueryExecutor();
            var sut = CreateSystemUnderTest(executor);

            await sut.RegisterDeviceNameAsync("Alice");

            Assert.That(executor.WasCalled, Is.True);
            Assert.That(executor.CapturedQuery.Parameters.Any(p => Equals(p.Value, SystemInfo.deviceUniqueIdentifier)),
                Is.True, "the request should bind this device's own identifier");
        }

        [Test]
        public async Task UploadAsync_WithCaptureData_IssuesInsertQueryToExecutor()
        {
            var executor = new FakeQueryExecutor();
            var sut = CreateSystemUnderTest(executor);
            var metadata = new Metadata
            {
                CaptureConditions = new InitializeAction
                {
                    DeviceUniqueIdentifier = "device-1",
                    CaptureDateTime = new DateTime(2026, 1, 1),
                },
            };
            var yamlPath = Path.Combine(CreateTempDirectory(), "capture.yaml");
            await File.WriteAllTextAsync(yamlPath, "---\n!NoteAction\n");

            await sut.UploadAsync(metadata, yamlPath);

            Assert.That(executor.WasCalled, Is.True);
            Assert.That(executor.CapturedQuery.Sql, Does.Contain("INSERT"));
        }

        [Test]
        public async Task DownloadAsync_ExecutorReturnsRow_SavesCaptureAndMetadataYamlFromRow()
        {
            var executor = new FakeQueryExecutor
            {
                Result = new[]
                {
                    new QueryResultRow(new Dictionary<string, object?>
                    {
                        ["capture_raw_yaml"] = "CAPTURE-YAML-BODY",
                        ["metadata_raw_yaml"] = "METADATA-YAML-BODY",
                    }),
                },
            };
            var sut = CreateSystemUnderTest(executor);
            var captureDateTime = new DateTime(2026, 1, 2, 3, 4, 5, 678);
            var metadata = new Metadata
            {
                CaptureConditions = new InitializeAction
                {
                    DeviceUniqueIdentifier = "device-1",
                    CaptureDateTime = captureDateTime,
                },
            };
            var destinationDirectory = CreateTempDirectory();

            await sut.DownloadAsync(metadata, destinationDirectory);

            var expectedFileName = captureDateTime.ToString("yyyyMMddHHmmssfff");
            var yamlPath = Path.Combine(destinationDirectory, expectedFileName + ".yaml");
            var metaPath = Path.Combine(destinationDirectory, expectedFileName + ".meta");
            Assert.That(File.Exists(yamlPath), Is.True);
            Assert.That(await File.ReadAllTextAsync(yamlPath), Is.EqualTo("CAPTURE-YAML-BODY"));
            Assert.That(File.Exists(metaPath), Is.True);
            Assert.That(await File.ReadAllTextAsync(metaPath), Is.EqualTo("METADATA-YAML-BODY"));
        }
    }
}
