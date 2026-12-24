// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.IO;
using NUnit.Framework;
using UnityEditor;

namespace Ukai.Editor
{
    [TestFixture]
    public class SkillInstallerTest
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.GetFullPath(FileUtil.GetUniqueTempPathInProject());
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_root, true);
        }

        [Test]
        public void CopyDirectory_DestinationHasFiles_OverwritesSameNameAndKeepsOthers()
        {
            var source = Path.Combine(_root, "source");
            var destination = Path.Combine(_root, "destination");
            Directory.CreateDirectory(Path.Combine(source, "skill", "references"));
            Directory.CreateDirectory(Path.Combine(destination, "skill"));
            File.WriteAllText(Path.Combine(source, "skill", "SKILL.md"), "new");
            File.WriteAllText(Path.Combine(source, "skill", "references", "a.md"), "nested");
            File.WriteAllText(Path.Combine(destination, "skill", "SKILL.md"), "old");
            File.WriteAllText(Path.Combine(destination, "other.md"), "other");

            SkillInstaller.CopyDirectory(source, destination);

            Assert.That(File.ReadAllText(Path.Combine(destination, "skill", "SKILL.md")), Is.EqualTo("new"));
            Assert.That(File.ReadAllText(Path.Combine(destination, "skill", "references", "a.md")),
                Is.EqualTo("nested"));
            Assert.That(File.ReadAllText(Path.Combine(destination, "other.md")), Is.EqualTo("other"));
        }
    }
}
