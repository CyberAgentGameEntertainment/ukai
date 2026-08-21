// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Ukai.Internals
{
    [TestFixture]
    public class CommandLineArgsTest
    {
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
