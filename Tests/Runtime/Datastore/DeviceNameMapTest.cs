// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TestHelper.RuntimeInternals;

namespace Ukai.Datastore
{
    [TestFixture]
    public class DeviceNameMapTest
    {
        [Test]
        public void Parse_ValidLines_ReturnsEntries()
        {
            const string tsv = "device-1\tAlice\ndevice-2\tBob\n";

            var sut = DeviceNameMap.Parse(tsv);

            Assert.That(sut.Entries, Is.EquivalentTo(new (string, string)[]
            {
                ("device-1", "Alice"),
                ("device-2", "Bob"),
            }));
        }

        [TestCase("")]
        [TestCase("single-column")]
        [TestCase("\t")]
        public void Parse_MalformedLines_SkipsThem(string malformedLine)
        {
            var tsv = $"device-1\tAlice\n{malformedLine}\ndevice-2\tBob\n";

            var sut = DeviceNameMap.Parse(tsv);

            Assert.That(sut.Entries.Count, Is.EqualTo(2), "only the two well-formed lines should remain");
            Assert.That(sut.Entries, Is.EquivalentTo(new (string, string)[]
            {
                ("device-1", "Alice"),
                ("device-2", "Bob"),
            }));
        }

        [Test]
        public void Load_MissingFile_ReturnsEmpty()
        {
            var path = PathHelper.CreateTemporaryFilePath("tsv");
            if (File.Exists(path)) File.Delete(path);

            var sut = DeviceNameMap.Load(path);

            Assert.That(sut.Entries, Is.Empty);
        }

        [Test]
        public void Load_ExistingFile_ReturnsParsedEntries()
        {
            var path = PathHelper.CreateTemporaryFilePath("tsv");
            File.WriteAllText(path, "device-1\tAlice\ndevice-2\tBob\n");

            var sut = DeviceNameMap.Load(path);

            Assert.That(sut.Entries, Is.EquivalentTo(new (string, string)[]
            {
                ("device-1", "Alice"),
                ("device-2", "Bob"),
            }));
        }

        [Test]
        public void ToTsv_Entries_ProducesTabSeparatedLines()
        {
            var sut = new DeviceNameMap(new List<(string DeviceUniqueIdentifier, string DeviceName)>
            {
                ("device-1", "Alice"),
                ("device-2", "Bob"),
            });

            var tsv = sut.ToTsv();

            var lines = tsv.Split('\n').Where(line => line.Length > 0).ToArray();
            Assert.That(lines, Is.EqualTo(new[] { "device-1\tAlice", "device-2\tBob" }));
        }

        [Test]
        public void RoundTrip_ParseOfToTsv_PreservesEntries()
        {
            var original = new DeviceNameMap(new List<(string DeviceUniqueIdentifier, string DeviceName)>
            {
                ("device-1", "Alice"),
                ("device-2", "Bob"),
            });

            var tsv = original.ToTsv();
            var parsed = DeviceNameMap.Parse(tsv);

            Assert.That(parsed.Entries, Is.EqualTo(original.Entries));
        }

        [Test]
        public void Save_ParentDirectoryMissing_CreatesDirectoryAndFile()
        {
            var seed = PathHelper.CreateTemporaryFilePath("tsv");
            var nestedDirectory = Path.Combine(Path.GetDirectoryName(seed)!, "nested-" + Path.GetFileNameWithoutExtension(seed));
            var path = Path.Combine(nestedDirectory, "DeviceNameMap.tsv");
            // PathHelper names this deterministically per test method, so a directory created by a
            // previous run would otherwise leak into this run.
            if (Directory.Exists(nestedDirectory))
            {
                Directory.Delete(nestedDirectory, recursive: true);
            }
            Assume.That(Directory.Exists(nestedDirectory), Is.False);
            var sut = new DeviceNameMap(new List<(string DeviceUniqueIdentifier, string DeviceName)> { ("device-1", "Alice") });

            sut.Save(path);

            Assert.That(File.Exists(path), Is.True);
        }

        [Test]
        public void Save_ExistingFile_OverwritesContent()
        {
            var path = PathHelper.CreateTemporaryFilePath("tsv");
            File.WriteAllText(path, "stale-device\tStale Name\n");
            var sut = new DeviceNameMap(new List<(string DeviceUniqueIdentifier, string DeviceName)> { ("device-1", "Alice") });

            sut.Save(path);

            Assert.That(File.ReadAllText(path), Is.EqualTo(sut.ToTsv()));
        }

        [Test]
        public void DefaultPath_ReturnsDeviceNameMapUnderBaseDirectory()
        {
            var expected = Path.Combine(Config.BaseDirectory, "DeviceNameMap.tsv");

            Assert.That(DeviceNameMap.DefaultPath, Is.EqualTo(expected));
        }
    }
}
