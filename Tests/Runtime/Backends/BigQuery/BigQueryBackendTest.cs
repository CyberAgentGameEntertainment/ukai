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
        public async Task SearchAsync_ExecutorReturnsRows_ReturnsMetadataList()
        {
            var executor = new FakeQueryExecutor
            {
                Result = new[]
                {
                    new QueryResultRow(new Dictionary<string, object?>
                        { ["metadata_raw_yaml"] = "title: Found Capture\n" }),
                },
            };
            var sut = CreateSystemUnderTest(executor);

            var result = await sut.SearchAsync("keyword");

            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(result[0].Title, Is.EqualTo("Found Capture"));
        }

        [Test]
        [Category("Acceptance")]
        public async Task SearchAsync_QueryWithEverySearchKey_BindsTheParsedCriteriaAsQueryParameters()
        {
            var executor = new FakeQueryExecutor();
            var sut = CreateSystemUnderTest(executor);

            await sut.SearchAsync("from:2026/01/02 to:2026/01/03 device:device-1 tag:regression tag:ios");

            var parameters = executor.CapturedQuery.Parameters;
            Assert.That(parameters.Single(p => p.Name == "from_date_time").Value,
                Is.EqualTo(BigQueryTimestamp.ToUtcMicroseconds(new DateTime(2026, 1, 2))), "from");
            Assert.That(parameters.Single(p => p.Name == "to_date_time_exclusive").Value,
                Is.EqualTo(BigQueryTimestamp.ToUtcMicroseconds(new DateTime(2026, 1, 4))), "to");
            Assert.That(parameters.Single(p => p.Name == "device_unique_identifier").Value, Is.EqualTo("device-1"),
                "device");
            Assert.That(parameters.Single(p => p.Name == "tags").Value, Is.EqualTo(new[] { "regression", "ios" }),
                "tags");
        }

        [Test]
        [Category("Acceptance")]
        public void SearchAsync_QueryWithAnUnparseableDateValue_ThrowsArgumentException()
        {
            var executor = new FakeQueryExecutor();
            var sut = CreateSystemUnderTest(executor);

            Assert.ThrowsAsync<ArgumentException>(async () => await sut.SearchAsync("from:2026-01-02"));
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
        [Category("Acceptance")]
        public async Task FetchTagCandidatesAsync_ExecutorReturnsRows_ReturnsTheTagList()
        {
            var executor = new FakeQueryExecutor
            {
                Result = new[]
                {
                    new QueryResultRow(new Dictionary<string, object?> { ["tag"] = "regression" }),
                    new QueryResultRow(new Dictionary<string, object?> { ["tag"] = "ios" }),
                },
            };
            var sut = CreateSystemUnderTest(executor);

            var result = await sut.FetchTagCandidatesAsync();

            Assert.That(result, Is.EqualTo(new[] { "regression", "ios" }));
        }

        [Test]
        public async Task FetchTagCandidatesAsync_ExecutorReturnsNoRows_ReturnsAnEmptyList()
        {
            var executor = new FakeQueryExecutor { Result = Array.Empty<QueryResultRow>() };
            var sut = CreateSystemUnderTest(executor);

            var result = await sut.FetchTagCandidatesAsync();

            Assert.That(result, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        public async Task FetchTagCandidatesAsync_Always_QueriesTheTagCandidatesTable()
        {
            var executor = new FakeQueryExecutor();
            var sut = CreateSystemUnderTest(executor);

            await sut.FetchTagCandidatesAsync();

            Assert.That(executor.CapturedQuery.Sql, Does.Contain($"{ProjectId}.{DatasetId}.tag_candidates"));
        }

        [Test]
        [Category("Acceptance")]
        public async Task RegisterTagCandidatesAsync_WithTags_IssuesAnInsertQueryToTheExecutor()
        {
            var executor = new FakeQueryExecutor();
            var sut = CreateSystemUnderTest(executor);

            await sut.RegisterTagCandidatesAsync(new[] { "regression" });

            Assert.That(executor.WasCalled, Is.True);
            Assert.That(executor.CapturedQuery.Sql, Does.Contain("INSERT"));
            Assert.That(executor.CapturedQuery.Sql, Does.Contain($"{ProjectId}.{DatasetId}.tag_candidates"));
        }

        [Test]
        public async Task RegisterTagCandidatesAsync_EmptyTags_DoesNotQueryTheExecutor()
        {
            var executor = new FakeQueryExecutor();
            var sut = CreateSystemUnderTest(executor);

            await sut.RegisterTagCandidatesAsync(Array.Empty<string>());

            Assert.That(executor.WasCalled, Is.False);
        }

        [Test]
        public async Task SearchAsync_QueryCarriesTags_BindsTheTagsParameterInTheIssuedQuery()
        {
            var executor = new FakeQueryExecutor();
            var sut = CreateSystemUnderTest(executor);

            await sut.SearchAsync("tag:regression");

            var parameter = executor.CapturedQuery.Parameters.Single(p => p.Name == "tags");
            Assert.That(parameter.Value, Is.EqualTo(new[] { "regression" }));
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
