// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Ukai.Internals
{
    [TestFixture]
    public class CommandLineArgsTest
    {
        [Test]
        public void DictionaryFromCommandLineArgs_FlagAndKeyValue_ParsedCorrectly()
        {
            var args = new[] { "-flag1", "-key1", "value1", "-flag2" };

            var actual = CommandLineArgs.DictionaryFromCommandLineArgs(args);

            Assert.That(actual, Is.EquivalentTo(new[]
            {
                new System.Collections.Generic.KeyValuePair<string, string>("-flag1", string.Empty),
                new System.Collections.Generic.KeyValuePair<string, string>("-key1", "value1"),
                new System.Collections.Generic.KeyValuePair<string, string>("-flag2", string.Empty),
            }));
        }

        [Test]
        public void GetBaseDirectory_WithArgument_GotSpecifiedDirectory()
        {
            var actual = CommandLineArgs.GetBaseDirectory(new[] { "-ukaiBaseDirectory", "/custom/path" });

            Assert.That(actual, Is.EqualTo("/custom/path"));
        }

        [Test]
        public void GetBaseDirectory_WithoutArgument_GotDefaultDirectory()
        {
            var actual = CommandLineArgs.GetBaseDirectory(new string[0]);

            Assert.That(actual, Is.EqualTo(Path.Combine(Application.persistentDataPath, "Ukai")));
        }
    }
}
