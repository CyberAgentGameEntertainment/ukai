// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.RuntimeInternals;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ukai.Internals
{
    [TestFixture]
    public class CaptureDataTransferTest
    {
        private string _yamlFilePath;

        [SetUp]
        public void SetUp()
        {
            _yamlFilePath = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(_yamlFilePath, "---\n!NoteAction\n");
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_yamlFilePath)) File.Delete(_yamlFilePath);
            var metaPath = Config.GetMetadataPath(_yamlFilePath);
            if (File.Exists(metaPath)) File.Delete(metaPath);
        }

        // --- UploadAsync ---

        [Test]
        public async Task UploadAsync_NotUploaded_SendsCaptureYamlBody()
        {
            var metadata = new Metadata { Uploaded = false };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(spyBackend.WasUploadCaptureDataAsyncCalled, Is.True, "upload was called");
            Assert.That(spyBackend.UploadedCaptureRawYaml, Is.Not.Null, "capture yaml body");
        }

        [Test]
        public async Task UploadAsync_AlreadyUploaded_SendsNullCaptureYaml()
        {
            var metadata = new Metadata { Uploaded = true };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(spyBackend.WasUploadCaptureDataAsyncCalled, Is.True, "upload was called");
            Assert.That(spyBackend.UploadedCaptureRawYaml, Is.Null, "capture yaml body");
        }

        [Test]
        [Category("Acceptance")]
        public async Task UploadAsync_NotUploaded_TheUploadedMetadataYamlReadsUploadedTrue()
        {
            var metadata = new Metadata { Uploaded = false };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(spyBackend.UploadedMetadataRawYaml, Is.Not.Null, "metadata yaml body");
            var deserialized = MetadataYamlSerializer.Deserialize(spyBackend.UploadedMetadataRawYaml!);
            Assert.That(deserialized.Uploaded, Is.True, "Uploaded flag");
        }

        [Test]
        public async Task UploadAsync_Success_OverwritesLocalMetadataWithUploadedOn()
        {
            var metadata = new Metadata { Uploaded = false };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            var metaPath = Config.GetMetadataPath(_yamlFilePath);
            Assert.That(File.Exists(metaPath), Is.True, "local .meta.yaml file should be overwritten after upload");
            var deserialized = MetadataYamlSerializer.Deserialize(await File.ReadAllTextAsync(metaPath));
            Assert.That(deserialized.Uploaded, Is.True, "Uploaded flag");
        }

        [Test]
        public async Task UploadAsync_TransportFailure_RestoresUploadedFlag()
        {
            var metadata = new Metadata { Uploaded = false };
            var spyBackend = new SpyBackend
                { UploadCaptureDataAsyncException = new BackendException("upload failed") };

            // The transport failure must actually be thrown (and rethrown by UploadAsync) for this
            // scenario to be meaningful; otherwise "the flag is unchanged" would hold vacuously.
            var caught = await AsyncAssert.CatchAsync<BackendException>(() =>
                CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath));

            Assert.That(caught, Is.Not.Null, "the transport failure was thrown");
            Assert.That(metadata.Uploaded, Is.False, "Uploaded flag");
        }

        [Test]
        public async Task UploadAsync_TransportFailure_DoesNotOverwriteLocalMetadata()
        {
            var metadata = new Metadata { Uploaded = false };
            var spyBackend = new SpyBackend
                { UploadCaptureDataAsyncException = new BackendException("upload failed") };

            var caught = await AsyncAssert.CatchAsync<BackendException>(() =>
                CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath));

            Assert.That(caught, Is.Not.Null, "the transport failure was thrown");
            var metaPath = Config.GetMetadataPath(_yamlFilePath);
            Assert.That(File.Exists(metaPath), Is.False, "local .meta.yaml file");
        }

        [Test]
        public async Task UploadAsync_TransportFailure_Rethrows()
        {
            var metadata = new Metadata { Uploaded = false };
            var spyBackend = new SpyBackend
                { UploadCaptureDataAsyncException = new BackendException("upload failed") };

            var caught = await AsyncAssert.CatchAsync<BackendException>(() =>
                CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath));

            Assert.That(caught, Is.Not.Null);
        }

        // --- UploadAsync: tag-candidate registration (best-effort) ---

        [Test]
        [Category("Acceptance")]
        public async Task UploadAsync_MetadataWithTags_RegistersThoseTagsAsCandidates()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression", "ios" } };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(spyBackend.RegisteredTagCandidates, Is.EquivalentTo(new[] { "regression", "ios" }));
        }

        [Test]
        public async Task UploadAsync_MetadataTagsAreUnnormalized_RegistersNormalizedTags()
        {
            var metadata = new Metadata
            {
                Uploaded = false,
                Tags = new List<string> { " regression ", "regression", "", "   " },
            };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(spyBackend.RegisteredTagCandidates, Is.Not.Null);
            Assert.That(spyBackend.RegisteredTagCandidates, Does.Not.Contain(""));
            Assert.That(spyBackend.RegisteredTagCandidates, Does.Not.Contain(" regression "));
            Assert.That(spyBackend.RegisteredTagCandidates!.Count(tag => tag == "regression"), Is.EqualTo(1));
        }

        private static readonly object?[] NullOrEmptyTagsSource =
        {
            null,
            Array.Empty<string>(),
        };

        [TestCaseSource(nameof(NullOrEmptyTagsSource))]
        public async Task UploadAsync_MetadataWithoutTags_DoesNotRegisterTagCandidates(string[]? tags)
        {
            var metadata = new Metadata { Uploaded = false, Tags = tags?.ToList() };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(spyBackend.WasRegisterTagCandidatesAsyncCalled, Is.False);
        }

        [Test]
        [Category("Acceptance")]
        public async Task UploadAsync_TagCandidateRegistrationFails_CompletesWithoutRethrowing()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var spyBackend = new SpyBackend
                { RegisterTagCandidatesAsyncException = new Exception("register failed") };

            LogAssert.Expect(LogType.Exception, new Regex("register failed"));

            // Reaching this assertion at all is the test: had UploadAsync rethrown, the await above would
            // have propagated the exception and failed the test before this line ever ran.
            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(spyBackend.WasRegisterTagCandidatesAsyncCalled, Is.True);
        }

        [Test]
        [Category("Acceptance")]
        public async Task UploadAsync_TagCandidateRegistrationFails_LogsTheFailure()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var spyBackend = new SpyBackend
                { RegisterTagCandidatesAsyncException = new Exception("register failed") };

            LogAssert.Expect(LogType.Exception, new Regex("register failed"));

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);
        }

        [Test]
        public async Task UploadAsync_TagCandidateRegistrationFails_KeepsTheUploadedFlagOn()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var spyBackend = new SpyBackend
                { RegisterTagCandidatesAsyncException = new Exception("register failed") };

            LogAssert.Expect(LogType.Exception, new Regex("register failed"));

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(metadata.Uploaded, Is.True);
        }

        [Test]
        public async Task UploadAsync_TagCandidateRegistrationFails_StillWritesTheLocalMetadataFile()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var spyBackend = new SpyBackend
                { RegisterTagCandidatesAsyncException = new Exception("register failed") };

            LogAssert.Expect(LogType.Exception, new Regex("register failed"));

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            var metaPath = Config.GetMetadataPath(_yamlFilePath);
            Assert.That(File.Exists(metaPath), Is.True);
            var deserialized = MetadataYamlSerializer.Deserialize(await File.ReadAllTextAsync(metaPath));
            Assert.That(deserialized.Uploaded, Is.True);
        }

        [Test]
        public async Task UploadAsync_TagCandidateRegistrationIsCancelled_Rethrows()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var spyBackend = new SpyBackend
                { RegisterTagCandidatesAsyncException = new OperationCanceledException() };

            var caught = await AsyncAssert.CatchAsync<OperationCanceledException>(() =>
                CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath));

            Assert.That(caught, Is.Not.Null);
        }

        [Test]
        public async Task UploadAsync_MetadataWithUnnormalizedTags_NormalizesMetadataTagsBeforeUpload()
        {
            // metadata (not just metadataRawYaml) is passed to IBackend.UploadCaptureDataAsync -- a
            // third-party implementation reading metadata.Tags directly (as BigQueryBackend does, for
            // the "tags" column) must see already-normalized tags, matching the guarantee IBackend
            // documents for SearchQuery.Tags.
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { " regression ", "regression" } };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(metadata.Tags, Is.EqualTo(new[] { "regression" }));
        }

        [Test]
        public async Task UploadAsync_MetadataWithOnlyBlankTags_NormalizesMetadataTagsToNull()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "", "   " } };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(metadata.Tags, Is.Null);
        }

        [Test]
        public async Task UploadAsync_MetadataWithUnnormalizedTags_TheUploadedMetadataYamlCarriesNormalizedTags()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { " regression ", "regression" } };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(spyBackend.UploadedMetadataRawYaml, Is.Not.Null);
            var deserialized = MetadataYamlSerializer.Deserialize(spyBackend.UploadedMetadataRawYaml!);
            Assert.That(deserialized.Tags, Is.EqualTo(new[] { "regression" }));
        }

        [Test]
        public async Task UploadAsync_MetadataWithoutTags_LocalMetadataFileKeepsNullTags()
        {
            var metadata = new Metadata { Uploaded = false, Tags = null };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            var metaPath = Config.GetMetadataPath(_yamlFilePath);
            var deserialized = MetadataYamlSerializer.Deserialize(await File.ReadAllTextAsync(metaPath));
            Assert.That(deserialized.Tags, Is.Null);
        }

        [Test]
        [Category("Acceptance")]
        public async Task UploadAsync_MetadataWithTags_TheUploadedMetadataYamlCarriesThoseTags()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression", "ios" } };
            var spyBackend = new SpyBackend();

            await CaptureDataTransfer.UploadAsync(spyBackend, metadata, _yamlFilePath);

            Assert.That(spyBackend.UploadedMetadataRawYaml, Is.Not.Null);
            var deserialized = MetadataYamlSerializer.Deserialize(spyBackend.UploadedMetadataRawYaml!);
            Assert.That(deserialized.Tags, Is.EqualTo(new[] { "regression", "ios" }));
        }

        // --- DownloadAsync ---

        [Test]
        public async Task DownloadAsync_FetchSucceeds_SavesCaptureYamlToTimestampedFile()
        {
            var captureDateTime = new DateTime(2026, 1, 2, 3, 4, 5, 678);
            var metadata = new Metadata
                { CaptureConditions = new InitializeAction { CaptureDateTime = captureDateTime } };
            var spyBackend = new SpyBackend
            {
                FetchCaptureRawYamlResult = "CAPTURE-YAML-BODY",
                FetchMetadataRawYamlResult = "METADATA-YAML-BODY",
            };
            var destinationDirectory = CreateTempDestinationDirectory();

            await CaptureDataTransfer.DownloadAsync(spyBackend, metadata, destinationDirectory);

            var expectedFileName = captureDateTime.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
            var yamlPath = Path.Combine(destinationDirectory, expectedFileName + ".yaml");
            Assert.That(File.Exists(yamlPath), Is.True, "capture yaml file should be saved");
            Assert.That(await File.ReadAllTextAsync(yamlPath), Is.EqualTo("CAPTURE-YAML-BODY"));
        }

        [Test]
        public async Task DownloadAsync_FetchSucceeds_SavesMetadataToTimestampedFile()
        {
            var captureDateTime = new DateTime(2026, 1, 2, 3, 4, 5, 678);
            var metadata = new Metadata
                { CaptureConditions = new InitializeAction { CaptureDateTime = captureDateTime } };
            var spyBackend = new SpyBackend
            {
                FetchCaptureRawYamlResult = "CAPTURE-YAML-BODY",
                FetchMetadataRawYamlResult = "METADATA-YAML-BODY",
            };
            var destinationDirectory = CreateTempDestinationDirectory();

            await CaptureDataTransfer.DownloadAsync(spyBackend, metadata, destinationDirectory);

            var expectedFileName = captureDateTime.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
            var metaPath = Path.Combine(destinationDirectory, expectedFileName + ".meta.yaml");
            Assert.That(File.Exists(metaPath), Is.True, "metadata file should be saved");
            Assert.That(await File.ReadAllTextAsync(metaPath), Is.EqualTo("METADATA-YAML-BODY"));
        }

        [Test]
        public async Task DownloadAsync_DestinationDirectoryMissing_CreatesDirectory()
        {
            var metadata = new Metadata { CaptureConditions = new InitializeAction { CaptureDateTime = DateTime.Now } };
            var spyBackend = new SpyBackend
            {
                FetchCaptureRawYamlResult = "CAPTURE-YAML-BODY",
                FetchMetadataRawYamlResult = "METADATA-YAML-BODY",
            };
            var destinationDirectory = Path.Combine(CreateTempDestinationDirectory(), "missing-subdirectory");
            Assume.That(Directory.Exists(destinationDirectory), Is.False);

            await CaptureDataTransfer.DownloadAsync(spyBackend, metadata, destinationDirectory);

            Assert.That(Directory.Exists(destinationDirectory), Is.True);
        }

        private static string CreateTempDestinationDirectory()
        {
            var seed = PathHelper.CreateTemporaryFilePath("yaml");
            var directory = Path.Combine(Path.GetDirectoryName(seed)!,
                Path.GetFileNameWithoutExtension(seed) + "-dest");
            // PathHelper names this deterministically per test method, so a subdirectory created by a
            // previous run (e.g. "missing-subdirectory") would otherwise leak into this run.
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }

            Directory.CreateDirectory(directory);
            return directory;
        }
    }
}
