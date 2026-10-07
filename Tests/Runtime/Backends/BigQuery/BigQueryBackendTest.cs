// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.Backends.BigQuery.TestDoubles;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ukai.Backends.BigQuery
{
    [TestFixture]
    public class BigQueryBackendTest
    {
        private const string ProjectId = "test-project";
        private const string DatasetId = "ukai_test";

        private static BigQueryBackend CreateSystemUnderTest(FakeQueryExecutor executor) =>
            new(executor, ProjectId, DatasetId);

        [Test]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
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

            var result = await sut.SearchAsync(new SearchQuery("keyword"));

            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].Title, Is.EqualTo("Found Capture"));
        }

        [Test]
        [Category("Acceptance")]
        public async Task SearchAsync_QueryWithEverySearchCriterion_BindsTheCriteriaAsQueryParameters()
        {
            var executor = new FakeQueryExecutor();
            var sut = CreateSystemUnderTest(executor);
            // SearchQuery.Parse is exercised on its own merits by SearchQueryTest; here it is only a
            // convenient way to build a query with every criterion populated.
            var query = SearchQuery.Parse("from:2026/01/02 to:2026/01/03 device:device-1 tag:regression tag:ios");

            await sut.SearchAsync(query);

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
        public async Task DeleteAsync_ExecutorReturnsNoRows_CompletesSuccessfully()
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

            await sut.DeleteAsync(metadata);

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
        public async Task UploadCaptureDataAsync_WithCaptureData_IssuesInsertQueryToExecutor()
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

            await sut.UploadCaptureDataAsync(metadata, "title: Found Capture\n", "---\n!NoteAction\n");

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

            await sut.SearchAsync(new SearchQuery(tags: new[] { "regression" }));

            var parameter = executor.CapturedQuery.Parameters.Single(p => p.Name == "tags");
            Assert.That(parameter.Value, Is.EqualTo(new[] { "regression" }));
        }

        [Test]
        public async Task FetchCaptureDataAsync_ExecutorReturnsRow_ReturnsTheCaptureAndMetadataYamlFromTheRow()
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
            var metadata = new Metadata
            {
                CaptureConditions = new InitializeAction
                {
                    DeviceUniqueIdentifier = "device-1",
                    CaptureDateTime = new DateTime(2026, 1, 2, 3, 4, 5, 678),
                },
            };

            var (captureRawYaml, metadataRawYaml) = await sut.FetchCaptureDataAsync(metadata);

            Assert.That(captureRawYaml, Is.EqualTo("CAPTURE-YAML-BODY"));
            Assert.That(metadataRawYaml, Is.EqualTo("METADATA-YAML-BODY"));
        }
    }
}
