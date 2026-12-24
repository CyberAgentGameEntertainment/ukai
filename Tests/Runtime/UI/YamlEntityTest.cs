#nullable enable

// Test-basis: Packages/jp.co.cyberagent.ukai/Skills~/editing-ukai-capture-data/SKILL.md

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TestHelper.RuntimeInternals;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ukai.UI
{
    [TestFixture]
    public class YamlEntityTest
    {
        private const string MetadataContent = @"!Metadata
captureConditions: !InitializeAction
  schemaVersion: 5
  captureDateTime: 2025-11-20T19:31:43.0913240+09:00
  deviceUniqueIdentifier: DAE711DC-2998-5A3D-B203-5EF55B4634FA
  deviceName: CA-20027163
  deviceModel: Mac14,6
  operatingSystem: Mac OS X 15.4.1
  screenWidth: 800
  screenHeight: 480
  applicationVersion: 0.1.0
  unityVersion: 6000.0.35f1
  activeSceneName: Playground
  timeoutSeconds: 1
  frameCount: 1291
  unscaledTime: 5.691014
  screenshot: 
actionCount: 4126
lastActiveSceneName: Playground
duration: 7.105438
title: 'This is title'
description: 'This is description'
expected: 'This is expected'
runAsAutomatedTest: true
";

        private string _metaFilePath;

        [SetUp]
        public void SetUp()
        {
            _metaFilePath = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(_metaFilePath, MetadataContent);
        }

        [Test]
        public void Constructor_ExistMeta_BuildDisplayName()
        {
            var sut = new YamlEntity("dummy.yaml", _metaFilePath, new Config());
            Assert.That(sut.DisplayName, Is.EqualTo("This is title (4,126 actions)"));
        }

        [Test]
        public void Constructor_NotExistMeta_BuildDisplayName()
        {
            var sut = new YamlEntity("dummy.yaml", "dummy.meta.yaml", new Config());
            Assert.That(sut.DisplayName, Is.EqualTo("dummy"));
        }

        // --- ReadAllDownloaded ---

        private static string CreateTempBaseDirectory([CallerMemberName] string? callerMemberName = null)
        {
            var seed = PathHelper.CreateTemporaryFilePath("yaml", callerMemberName: callerMemberName);
            var baseDirectory = Path.Combine(Path.GetDirectoryName(seed)!,
                Path.GetFileNameWithoutExtension(seed) + "-base");
            Directory.CreateDirectory(baseDirectory);
            return baseDirectory;
        }

        private static void CreateYamlFile(string baseDirectory, string deviceDirectoryName, string yamlFileName)
        {
            var deviceDirectory = Path.Combine(baseDirectory, deviceDirectoryName);
            Directory.CreateDirectory(deviceDirectory);
            File.WriteAllText(Path.Combine(deviceDirectory, yamlFileName), "---\n!NoteAction\n");
        }

        [Test]
        public void ReadAllDownloaded_MultipleDeviceDirectories_ReturnsMergedEntries()
        {
            var baseDirectory = CreateTempBaseDirectory();
            CreateYamlFile(baseDirectory, "device-a", "20260101000000000.yaml");
            CreateYamlFile(baseDirectory, "device-b", "20260102000000000.yaml");

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(entries.Select(e => Path.GetFileName(e.YamlFilePath)), Is.EquivalentTo(new[]
            {
                "20260101000000000.yaml", "20260102000000000.yaml",
            }));
        }

        [Test]
        public void ReadAllDownloaded_MyDeviceDirectory_IsExcluded()
        {
            var baseDirectory = CreateTempBaseDirectory();
            CreateYamlFile(baseDirectory, "MyDevice", "20260101000000000.yaml");
            CreateYamlFile(baseDirectory, "device-a", "20260102000000000.yaml");

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(entries.Select(e => Path.GetFileName(e.YamlFilePath)), Is.EqualTo(new[]
            {
                "20260102000000000.yaml",
            }));
        }

        [Test]
        public void ReadAllDownloaded_Entries_OrderedByFilenameDescending()
        {
            var baseDirectory = CreateTempBaseDirectory();
            CreateYamlFile(baseDirectory, "device-a", "20260101000000000.yaml");
            CreateYamlFile(baseDirectory, "device-b", "20260103000000000.yaml");
            CreateYamlFile(baseDirectory, "device-c", "20260102000000000.yaml");

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(entries.Select(e => Path.GetFileName(e.YamlFilePath)), Is.EqualTo(new[]
            {
                "20260103000000000.yaml", "20260102000000000.yaml", "20260101000000000.yaml",
            }));
        }

        [Test]
        public void ReadAllDownloaded_NoDeviceDirectories_ReturnsEmpty()
        {
            var baseDirectory = CreateTempBaseDirectory();

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(entries, Is.Empty);
        }

        // --- Listing rules of ReadAll and ReadAllDownloaded ---

        private const string DeviceDirectoryName = "device-a";

        private static string CreateTempDeviceDirectory(string baseDirectory)
        {
            var deviceDirectory = Path.Combine(baseDirectory, DeviceDirectoryName);
            Directory.CreateDirectory(deviceDirectory);
            return deviceDirectory;
        }

        private static void CreateFiles(string directory, params string[] fileNames)
        {
            Array.ForEach(fileNames, x => File.WriteAllText(Path.Combine(directory, x), string.Empty));
        }

        private static void CreateLegacyMetaFile(string directory, bool exists)
        {
            if (exists)
            {
                File.WriteAllText(Path.Combine(directory, "20260101000000000.meta"),
                    "!Metadata\ntitle: 'Legacy title'\nactionCount: 1\n");
            }
        }

        private static string[] CaptureFileNames(int count) =>
            Enumerable.Range(1, count).Select(x => $"2026010{x}000000000.yaml").ToArray();

        private static IEnumerable<string> FileNamesOf(IEnumerable<YamlEntity> entries) =>
            entries.Select(x => Path.GetFileName(x.YamlFilePath));

        [Test]
        public void ReadAll_CaptureFiles_ListsEachCaptureFile([Values(1, 3)] int count)
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            var fileNames = CaptureFileNames(count);
            CreateFiles(directory, fileNames);

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(FileNamesOf(entries), Is.EquivalentTo(fileNames));
        }

        [Test]
        public void ReadAllDownloaded_CaptureFiles_ListsEachCaptureFile([Values(1, 3)] int count)
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            var fileNames = CaptureFileNames(count);
            CreateFiles(directory, fileNames);

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(FileNamesOf(entries), Is.EquivalentTo(fileNames));
        }

        [Test]
        public void ReadAll_NoCaptureFiles_ReturnsEmpty()
        {
            var directory = CreateTempDeviceDirectory(CreateTempBaseDirectory());

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(entries, Is.Empty);
        }

        [Test]
        public void ReadAll_MetadataFile_IsNotListed()
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");
            File.WriteAllText(Path.Combine(directory, "20260101000000000.meta.yaml"), MetadataContent);
            File.WriteAllText(Path.Combine(directory, "20260102000000000.meta.yaml"), MetadataContent);

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(FileNamesOf(entries), Is.EqualTo(new[] { "20260101000000000.yaml" }));
        }

        [Test]
        public void ReadAllDownloaded_MetadataFile_IsNotListed()
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");
            File.WriteAllText(Path.Combine(directory, "20260101000000000.meta.yaml"), MetadataContent);
            File.WriteAllText(Path.Combine(directory, "20260102000000000.meta.yaml"), MetadataContent);

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(FileNamesOf(entries), Is.EqualTo(new[] { "20260101000000000.yaml" }));
        }

        [Test]
        public void ReadAll_NonYamlFile_IsNotListed()
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.meta", "20260101000000000.txt");

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(entries, Is.Empty);
        }

        [Test]
        public void ReadAllDownloaded_NonYamlFile_IsNotListed()
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.meta", "20260101000000000.txt");

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(entries, Is.Empty);
        }

        [Test]
        public void ReadAll_MetadataFileExists_EntryShowsItsMetadata()
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");
            File.WriteAllText(Path.Combine(directory, "20260101000000000.meta.yaml"), MetadataContent);

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("This is title"), "title");
            Assert.That(entries.Single().ActionCount, Is.EqualTo(4126), "action count");
        }

        [Test]
        public void ReadAllDownloaded_MetadataFileExists_EntryShowsItsMetadata()
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");
            File.WriteAllText(Path.Combine(directory, "20260101000000000.meta.yaml"), MetadataContent);

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("This is title"), "title");
            Assert.That(entries.Single().ActionCount, Is.EqualTo(4126), "action count");
        }

        [Test]
        public void ReadAll_NoMetadataFile_EntryShowsFileNameAndZeroActions()
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("20260101000000000"), "title");
            Assert.That(entries.Single().ActionCount, Is.EqualTo(0), "action count");
        }

        [Test]
        public void ReadAllDownloaded_NoMetadataFile_EntryShowsFileNameAndZeroActions()
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("20260101000000000"), "title");
            Assert.That(entries.Single().ActionCount, Is.EqualTo(0), "action count");
        }

        [Test]
        public void ReadAll_EmptyTitleInMetadata_EntryShowsFileName()
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");
            File.WriteAllText(Path.Combine(directory, "20260101000000000.meta.yaml"), "!Metadata\ntitle: ''\n");

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("20260101000000000"));
        }

        [Test]
        public void ReadAllDownloaded_EmptyTitleInMetadata_EntryShowsFileName()
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");
            File.WriteAllText(Path.Combine(directory, "20260101000000000.meta.yaml"), "!Metadata\ntitle: ''\n");

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("20260101000000000"));
        }

        [Test]
        public void ReadAll_EmptyMetadataFile_EntryShowsFileNameAndZeroActions()
        {
            var directory = CreateTempDeviceDirectory(CreateTempBaseDirectory());
            CreateFiles(directory, "20260101000000000.yaml", "20260101000000000.meta.yaml");

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("20260101000000000"), "title");
            Assert.That(entries.Single().ActionCount, Is.EqualTo(0), "action count");
        }

        [Test]
        public void ReadAll_BrokenMetadataFile_LogsErrorAndEntryShowsFileNameAndZeroActions(
            [Values("!Metadata\ntitle: [", "# comment only\n")] string content)
        {
            var directory = CreateTempDeviceDirectory(CreateTempBaseDirectory());
            CreateFiles(directory, "20260101000000000.yaml");
            File.WriteAllText(Path.Combine(directory, "20260101000000000.meta.yaml"), content);
            LogAssert.Expect(LogType.Error, new Regex(@"20260101000000000\.meta\.yaml"));

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("20260101000000000"), "title");
            Assert.That(entries.Single().ActionCount, Is.EqualTo(0), "action count");
        }

        [Test]
        public void ReadAll_DirectoryDoesNotExist_ReturnsEmpty()
        {
            var directory = Path.Combine(CreateTempBaseDirectory(), "not-exist");

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(entries, Is.Empty);
        }

        [Test]
        public void ReadAllDownloaded_DirectoryDoesNotExist_ReturnsEmpty()
        {
            var directory = Path.Combine(CreateTempBaseDirectory(), "not-exist");

            var entries = YamlEntity.ReadAllDownloaded(directory, new Config());

            Assert.That(entries, Is.Empty);
        }

        [Test]
        public void ReadAll_MetadataFileExists_LegacyMetaFileDoesNotAffectEntry([Values] bool hasLegacyMetaFile)
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");
            File.WriteAllText(Path.Combine(directory, "20260101000000000.meta.yaml"), MetadataContent);
            CreateLegacyMetaFile(directory, hasLegacyMetaFile);

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("This is title"), "title");
            Assert.That(entries.Single().ActionCount, Is.EqualTo(4126), "action count");
        }

        [Test]
        public void ReadAllDownloaded_MetadataFileExists_LegacyMetaFileDoesNotAffectEntry(
            [Values] bool hasLegacyMetaFile)
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");
            File.WriteAllText(Path.Combine(directory, "20260101000000000.meta.yaml"), MetadataContent);
            CreateLegacyMetaFile(directory, hasLegacyMetaFile);

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("This is title"), "title");
            Assert.That(entries.Single().ActionCount, Is.EqualTo(4126), "action count");
        }

        [Test]
        public void ReadAll_NoMetadataFile_LegacyMetaFileDoesNotAffectEntry([Values] bool hasLegacyMetaFile)
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");
            CreateLegacyMetaFile(directory, hasLegacyMetaFile);

            var entries = YamlEntity.ReadAll(directory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("20260101000000000"), "title");
            Assert.That(entries.Single().ActionCount, Is.EqualTo(0), "action count");
        }

        [Test]
        public void ReadAllDownloaded_NoMetadataFile_LegacyMetaFileDoesNotAffectEntry([Values] bool hasLegacyMetaFile)
        {
            var baseDirectory = CreateTempBaseDirectory();
            var directory = CreateTempDeviceDirectory(baseDirectory);
            CreateFiles(directory, "20260101000000000.yaml");
            CreateLegacyMetaFile(directory, hasLegacyMetaFile);

            var entries = YamlEntity.ReadAllDownloaded(baseDirectory, new Config());

            Assert.That(entries.Single().Metadata.Title, Is.EqualTo("20260101000000000"), "title");
            Assert.That(entries.Single().ActionCount, Is.EqualTo(0), "action count");
        }
    }
}
