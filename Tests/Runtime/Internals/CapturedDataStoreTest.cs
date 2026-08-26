// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.IO;
using NUnit.Framework;
using TestHelper.RuntimeInternals;

namespace Ukai.Internals
{
    [TestFixture]
    public class CapturedDataStoreTest
    {
        private string _yamlPath;
        private string _metaPath;
        private string _screenshotDir;
        private Config _config;

        [SetUp]
        public void SetUp()
        {
            _yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(_yamlPath, "---\n!NoteAction\n");
            _config = new Config();
            _config.FilePath = _yamlPath;
            _metaPath = _config.MetadataPath;
            _screenshotDir = _config.ScreenshotDirectory;
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_yamlPath)) File.Delete(_yamlPath);
            if (File.Exists(_metaPath)) File.Delete(_metaPath);
            if (Directory.Exists(_screenshotDir)) Directory.Delete(_screenshotDir, true);
        }

        [Test]
        public void Delete_YamlMetaAndScreenshotDirectoryExist_RemovesAll()
        {
            File.WriteAllText(_metaPath, "title: test\n");
            Directory.CreateDirectory(_screenshotDir);
            File.WriteAllText(Path.Combine(_screenshotDir, "shot.png"), "PNG");

            CapturedDataStore.Delete(_config);

            Assert.That(File.Exists(_yamlPath), Is.False, "YAML should be deleted");
            Assert.That(File.Exists(_metaPath), Is.False, "metadata should be deleted");
            Assert.That(Directory.Exists(_screenshotDir), Is.False, "screenshot dir should be deleted");
        }

        [Test]
        public void Delete_MetaAndScreenshotsMissing_DoesNotThrow()
        {
            Assume.That(File.Exists(_metaPath), Is.False);
            Assume.That(Directory.Exists(_screenshotDir), Is.False);

            Assert.That(() => CapturedDataStore.Delete(_config), Throws.Nothing);

            Assert.That(File.Exists(_yamlPath), Is.False, "YAML should still be deleted");
        }
    }
}
