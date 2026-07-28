// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.RuntimeInternals;
using Ukai.Backends;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ukai
{
    [TestFixture]
    public class BackendBaseTest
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
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata, _yamlFilePath);

            Assert.That(sut.WasUploadCaptureDataAsyncCalled, Is.True);
            Assert.That(sut.UploadedCaptureRawYaml, Is.Not.Null);
        }

        [Test]
        public async Task UploadAsync_AlreadyUploaded_SendsNullCaptureYaml()
        {
            var metadata = new Metadata { Uploaded = true };
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata, _yamlFilePath);

            Assert.That(sut.WasUploadCaptureDataAsyncCalled, Is.True);
            Assert.That(sut.UploadedCaptureRawYaml, Is.Null);
        }

        [Test]
        public async Task UploadAsync_BeforeMetadataUpload_SetsUploadedFlagOn()
        {
            var metadata = new Metadata { Uploaded = false };
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata, _yamlFilePath);

            Assert.That(sut.WasUploadCaptureDataAsyncCalled, Is.True);
            Assert.That(sut.UploadedMetadata?.Uploaded, Is.True);
        }

        [Test]
        public async Task UploadAsync_Success_OverwritesLocalMetadataWithUploadedOn()
        {
            var metadata = new Metadata { Uploaded = false };
            var sut = new SpyBackendBase();
            var config = new Config();

            await sut.UploadAsync(metadata, _yamlFilePath);

            var metaPath = Config.GetMetadataPath(_yamlFilePath);
            Assert.That(File.Exists(metaPath), Is.True, "local .meta file should be overwritten after upload");
            var deserialized = config.DeserializeFromString<Metadata>(await File.ReadAllTextAsync(metaPath));
            Assert.That(deserialized.Uploaded, Is.True);
        }

        [Test]
        public async Task UploadAsync_WithoutYamlPath_DoesNotChangeUploadedFlag()
        {
            var metadata = new Metadata { Uploaded = false };
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata);

            Assert.That(metadata.Uploaded, Is.False);
        }

        [Test]
        public async Task UploadAsync_WithoutYamlPath_DoesNotOverwriteLocalMetadata()
        {
            var metadata = new Metadata { Uploaded = false };
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata);

            var metaPath = Config.GetMetadataPath(_yamlFilePath);
            Assert.That(File.Exists(metaPath), Is.False);
        }

        [Test]
        public async Task UploadAsync_TransportFailure_RestoresUploadedFlag()
        {
            var metadata = new Metadata { Uploaded = false };
            var sut = new SpyBackendBase { UploadCaptureDataAsyncException = new BackendException("upload failed") };

            // The transport failure must actually be thrown (and rethrown by UploadAsync) for this
            // scenario to be meaningful; otherwise "the flag is unchanged" would hold vacuously.
            var caught = await CatchAsync<BackendException>(() => sut.UploadAsync(metadata, _yamlFilePath));

            Assert.That(caught, Is.Not.Null);
            Assert.That(metadata.Uploaded, Is.False);
        }

        [Test]
        public async Task UploadAsync_TransportFailure_DoesNotOverwriteLocalMetadata()
        {
            var metadata = new Metadata { Uploaded = false };
            var sut = new SpyBackendBase { UploadCaptureDataAsyncException = new BackendException("upload failed") };

            var caught = await CatchAsync<BackendException>(() => sut.UploadAsync(metadata, _yamlFilePath));

            Assert.That(caught, Is.Not.Null);
            var metaPath = Config.GetMetadataPath(_yamlFilePath);
            Assert.That(File.Exists(metaPath), Is.False);
        }

        [Test]
        public async Task UploadAsync_TransportFailure_Rethrows()
        {
            var metadata = new Metadata { Uploaded = false };
            var sut = new SpyBackendBase { UploadCaptureDataAsyncException = new BackendException("upload failed") };

            var caught = await CatchAsync<BackendException>(() => sut.UploadAsync(metadata, _yamlFilePath));

            Assert.That(caught, Is.Not.Null);
        }

        // --- UploadAsync: tag-candidate registration (best-effort) ---

        [Test]
        [Category("Acceptance")]
        public async Task UploadAsync_MetadataWithTags_RegistersThoseTagsAsCandidates()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression", "ios" } };
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata, _yamlFilePath);

            Assert.That(sut.RegisteredTagCandidates, Is.EquivalentTo(new[] { "regression", "ios" }));
        }

        [Test]
        public async Task UploadAsync_MetadataTagsAreUnnormalized_RegistersNormalizedTags()
        {
            var metadata = new Metadata
            {
                Uploaded = false,
                Tags = new List<string> { " regression ", "regression", "", "   " },
            };
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata, _yamlFilePath);

            Assert.That(sut.RegisteredTagCandidates, Is.Not.Null);
            Assert.That(sut.RegisteredTagCandidates, Does.Not.Contain(""));
            Assert.That(sut.RegisteredTagCandidates, Does.Not.Contain(" regression "));
            Assert.That(sut.RegisteredTagCandidates!.Count(tag => tag == "regression"), Is.EqualTo(1));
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
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata, _yamlFilePath);

            Assert.That(sut.WasRegisterTagCandidatesAsyncCalled, Is.False);
        }

        [Test]
        public async Task UploadAsync_WithoutYamlPath_DoesNotRegisterTagCandidates()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata);

            Assert.That(sut.WasRegisterTagCandidatesAsyncCalled, Is.False);
        }

        [Test]
        [Category("Acceptance")]
        public async Task UploadAsync_TagCandidateRegistrationFails_CompletesWithoutRethrowing()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var sut = new SpyBackendBase { RegisterTagCandidatesAsyncException = new Exception("register failed") };

            LogAssert.Expect(LogType.Exception, new Regex("register failed"));

            // Reaching this assertion at all is the test: had UploadAsync rethrown, the await above would
            // have propagated the exception and failed the test before this line ever ran.
            await sut.UploadAsync(metadata, _yamlFilePath);

            Assert.That(sut.WasRegisterTagCandidatesAsyncCalled, Is.True);
        }

        [Test]
        [Category("Acceptance")]
        public async Task UploadAsync_TagCandidateRegistrationFails_LogsTheFailure()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var sut = new SpyBackendBase { RegisterTagCandidatesAsyncException = new Exception("register failed") };

            LogAssert.Expect(LogType.Exception, new Regex("register failed"));

            await sut.UploadAsync(metadata, _yamlFilePath);
        }

        [Test]
        public async Task UploadAsync_TagCandidateRegistrationFails_KeepsTheUploadedFlagOn()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var sut = new SpyBackendBase { RegisterTagCandidatesAsyncException = new Exception("register failed") };

            LogAssert.Expect(LogType.Exception, new Regex("register failed"));

            await sut.UploadAsync(metadata, _yamlFilePath);

            Assert.That(metadata.Uploaded, Is.True);
        }

        [Test]
        public async Task UploadAsync_TagCandidateRegistrationFails_StillWritesTheLocalMetadataFile()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var sut = new SpyBackendBase { RegisterTagCandidatesAsyncException = new Exception("register failed") };

            LogAssert.Expect(LogType.Exception, new Regex("register failed"));

            await sut.UploadAsync(metadata, _yamlFilePath);

            var metaPath = Config.GetMetadataPath(_yamlFilePath);
            Assert.That(File.Exists(metaPath), Is.True);
            var config = new Config();
            var deserialized = config.DeserializeFromString<Metadata>(await File.ReadAllTextAsync(metaPath));
            Assert.That(deserialized.Uploaded, Is.True);
        }

        [Test]
        public async Task UploadAsync_TagCandidateRegistrationIsCancelled_Rethrows()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression" } };
            var sut = new SpyBackendBase { RegisterTagCandidatesAsyncException = new OperationCanceledException() };

            var caught = await CatchAsync<OperationCanceledException>(() => sut.UploadAsync(metadata, _yamlFilePath));

            Assert.That(caught, Is.Not.Null);
        }

        [Test]
        public async Task UploadAsync_MetadataWithUnnormalizedTags_LeavesTheMetadataTagsUnchanged()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { " regression ", "regression" } };
            var tagsBeforeCall = new List<string>(metadata.Tags);
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata, _yamlFilePath);

            Assert.That(metadata.Tags, Is.EqualTo(tagsBeforeCall));
        }

        [Test]
        public async Task UploadAsync_MetadataWithoutTags_LocalMetadataFileKeepsNullTags()
        {
            var metadata = new Metadata { Uploaded = false, Tags = null };
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata, _yamlFilePath);

            var metaPath = Config.GetMetadataPath(_yamlFilePath);
            var config = new Config();
            var deserialized = config.DeserializeFromString<Metadata>(await File.ReadAllTextAsync(metaPath));
            Assert.That(deserialized.Tags, Is.Null);
        }

        [Test]
        [Category("Acceptance")]
        public async Task UploadAsync_MetadataWithTags_TheUploadedMetadataYamlCarriesThoseTags()
        {
            var metadata = new Metadata { Uploaded = false, Tags = new List<string> { "regression", "ios" } };
            var sut = new SpyBackendBase();

            await sut.UploadAsync(metadata, _yamlFilePath);

            Assert.That(sut.UploadedMetadataRawYaml, Is.Not.Null);
            var config = new Config();
            var deserialized = config.DeserializeFromString<Metadata>(sut.UploadedMetadataRawYaml!);
            Assert.That(deserialized.Tags, Is.EqualTo(new[] { "regression", "ios" }));
        }

        // --- DownloadAsync ---

        [Test]
        public async Task DownloadAsync_FetchSucceeds_SavesCaptureYamlToTimestampedFile()
        {
            var captureDateTime = new DateTime(2026, 1, 2, 3, 4, 5, 678);
            var metadata = new Metadata
                { CaptureConditions = new InitializeAction { CaptureDateTime = captureDateTime } };
            var sut = new SpyBackendBase
            {
                FetchCaptureRawYamlResult = "CAPTURE-YAML-BODY",
                FetchMetadataRawYamlResult = "METADATA-YAML-BODY",
            };
            var destinationDirectory = CreateTempDestinationDirectory();

            await sut.DownloadAsync(metadata, destinationDirectory);

            var expectedFileName = captureDateTime.ToString("yyyyMMddHHmmssfff");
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
            var sut = new SpyBackendBase
            {
                FetchCaptureRawYamlResult = "CAPTURE-YAML-BODY",
                FetchMetadataRawYamlResult = "METADATA-YAML-BODY",
            };
            var destinationDirectory = CreateTempDestinationDirectory();

            await sut.DownloadAsync(metadata, destinationDirectory);

            var expectedFileName = captureDateTime.ToString("yyyyMMddHHmmssfff");
            var metaPath = Path.Combine(destinationDirectory, expectedFileName + ".meta");
            Assert.That(File.Exists(metaPath), Is.True, "metadata file should be saved");
            Assert.That(await File.ReadAllTextAsync(metaPath), Is.EqualTo("METADATA-YAML-BODY"));
        }

        [Test]
        public async Task DownloadAsync_DestinationDirectoryMissing_CreatesDirectory()
        {
            var metadata = new Metadata { CaptureConditions = new InitializeAction { CaptureDateTime = DateTime.Now } };
            var sut = new SpyBackendBase
            {
                FetchCaptureRawYamlResult = "CAPTURE-YAML-BODY",
                FetchMetadataRawYamlResult = "METADATA-YAML-BODY",
            };
            var destinationDirectory = Path.Combine(CreateTempDestinationDirectory(), "missing-subdirectory");
            Assume.That(Directory.Exists(destinationDirectory), Is.False);

            await sut.DownloadAsync(metadata, destinationDirectory);

            Assert.That(Directory.Exists(destinationDirectory), Is.True);
        }

        // --- GetCaptureFileName ---

        [Test]
        public void GetCaptureFileName_GivenDateTime_ReturnsTimestampFormat()
        {
            var dateTime = new DateTime(2026, 3, 4, 5, 6, 7, 89);

            var actual = BackendBase.GetCaptureFileName(dateTime);

            Assert.That(actual, Is.EqualTo(dateTime.ToString("yyyyMMddHHmmssfff")));
        }

        // NUnit's Assert.ThrowsAsync blocks the calling thread while awaiting the delegate's Task,
        // which deadlocks under Unity's SynchronizationContext when the continuation needs to resume
        // on that same (blocked) thread. Awaiting directly in an async Task test method avoids the
        // blocking wait entirely.
        private static async Task<TException?> CatchAsync<TException>(Func<UniTask> action)
            where TException : Exception
        {
            try
            {
                await action();
            }
            catch (TException e)
            {
                return e;
            }

            return null;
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
