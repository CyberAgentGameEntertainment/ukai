// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.IO;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.RuntimeInternals;
using Ukai.Backends;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;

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

        // --- DownloadAsync ---

        [Test]
        public async Task DownloadAsync_FetchSucceeds_SavesCaptureYamlToTimestampedFile()
        {
            var captureDateTime = new DateTime(2026, 1, 2, 3, 4, 5, 678);
            var metadata = new Metadata { CaptureConditions = new InitializeAction { CaptureDateTime = captureDateTime } };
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
            var metadata = new Metadata { CaptureConditions = new InitializeAction { CaptureDateTime = captureDateTime } };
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
            var directory = Path.Combine(Path.GetDirectoryName(seed)!, Path.GetFileNameWithoutExtension(seed) + "-dest");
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
