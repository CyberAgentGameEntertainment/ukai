#nullable enable

using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using TestHelper.RuntimeInternals;

namespace Ukai.UI
{
    [TestFixture]
    public class YamlEntityTest
    {
        private string _metaFilePath;

        [SetUp]
        public void SetUp()
        {
            _metaFilePath = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(_metaFilePath, @"!Metadata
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
");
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
            var sut = new YamlEntity("dummy.yaml", "dummy.meta", new Config());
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
    }
}
