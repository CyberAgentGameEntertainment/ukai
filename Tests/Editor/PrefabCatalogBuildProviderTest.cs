// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/IntegrationGuide/Integration_ja.md
// Test-basis: https://github.com/Unity-Technologies/UnityCsReference/blob/master/Editor/Mono/Scripting/Compilers/MicrosoftResponseFileParser.cs

#nullable enable

using System.IO;
using NUnit.Framework;
using UnityEditor;

namespace Ukai.Editor
{
    [TestFixture]
    public class PrefabCatalogBuildProviderTest
    {
        private static string CreateCscRsp(string content)
        {
            var path = FileUtil.GetUniqueTempPathInProject();
            File.WriteAllText(path, content);
            return path;
        }

        [TestCase(" ")]
        [TestCase("\n")]
        [TestCase("\r")]
        [TestCase("\r\n")]
        public void GetCscRspDefines_MultipleDefineOptions_ReturnsSymbolsOfEveryOption(string separator)
        {
            var path = CreateCscRsp($"-define:FOO{separator}-define:ENABLE_CYBERAGENT_UKAI");

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.EqualTo(new[] { "FOO", "ENABLE_CYBERAGENT_UKAI" }));
        }

        [Test]
        public void GetCscRspDefines_DefineOptionAfterCommentSign_ReturnsNoSymbol()
        {
            var path = CreateCscRsp("# -define:ENABLE_CYBERAGENT_UKAI");

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        public void GetCscRspDefines_SpaceOrCommentSignInsideQuotes_ReturnsSymbolIncludingThatCharacter(
            [Values(' ', '#')] char character,
            [Values('"', '\'')] char quote)
        {
            var path = CreateCscRsp($"-define:{quote}FOO{character}BAR{quote}");

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.EqualTo(new[] { $"FOO{character}BAR" }));
        }

        [Test]
        public void GetCscRspDefines_FileDoesNotExist_ReturnsNoSymbol()
        {
            var path = FileUtil.GetUniqueTempPathInProject();

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        public void GetCscRspDefines_EmptyFile_ReturnsNoSymbol()
        {
            var path = CreateCscRsp(string.Empty);

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        public void GetCscRspDefines_DefineOption_ReturnsSymbol(
            [Values("-", "/")] string prefix,
            [Values("define", "d")] string name)
        {
            var path = CreateCscRsp($"{prefix}{name}:ENABLE_CYBERAGENT_UKAI");

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.EqualTo(new[] { "ENABLE_CYBERAGENT_UKAI" }));
        }

        [Test]
        public void GetCscRspDefines_OptionNameWithoutPrefix_ReturnsNoSymbol()
        {
            var path = CreateCscRsp("define:ENABLE_CYBERAGENT_UKAI");

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        public void GetCscRspDefines_UppercaseOptionName_ReturnsNoSymbol()
        {
            var path = CreateCscRsp("-DEFINE:ENABLE_CYBERAGENT_UKAI");

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        public void GetCscRspDefines_OtherOptionName_ReturnsNoSymbol()
        {
            var path = CreateCscRsp("-nowarn:ENABLE_CYBERAGENT_UKAI");

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.Empty);
        }

        [TestCase(';')]
        [TestCase(',')]
        public void GetCscRspDefines_MultipleSymbolsInOneOption_ReturnsEachSymbol(char separator)
        {
            var path = CreateCscRsp($"-define:FOO{separator}ENABLE_CYBERAGENT_UKAI");

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.EqualTo(new[] { "FOO", "ENABLE_CYBERAGENT_UKAI" }));
        }

        [TestCase('"')]
        [TestCase('\'')]
        public void GetCscRspDefines_QuotedSymbol_ReturnsSymbolWithoutQuotes(char quote)
        {
            var path = CreateCscRsp($"-define:{quote}ENABLE_CYBERAGENT_UKAI{quote}");

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.EqualTo(new[] { "ENABLE_CYBERAGENT_UKAI" }));
        }

        [TestCase("-define:ENABLE_CYBERAGENT_UKAI # comment")]
        [TestCase("-define:ENABLE_CYBERAGENT_UKAI#comment")]
        public void GetCscRspDefines_DefineOptionBeforeCommentSign_ReturnsSymbol(string content)
        {
            var path = CreateCscRsp(content);

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.EqualTo(new[] { "ENABLE_CYBERAGENT_UKAI" }));
        }

        [Test]
        public void GetCscRspDefines_DefineOptionOnLineAfterComment_ReturnsSymbol()
        {
            var path = CreateCscRsp("# comment\n-define:ENABLE_CYBERAGENT_UKAI");

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.EqualTo(new[] { "ENABLE_CYBERAGENT_UKAI" }));
        }

        [Test]
        public void GetCscRspDefines_DefineOption_OptionsOtherThanDefineDoNotAffectSymbols(
            [Values("-nowarn:0169", "-unsafe")] string otherOption,
            [Values("{0} -define:ENABLE_CYBERAGENT_UKAI", "-define:ENABLE_CYBERAGENT_UKAI {0}")]
            string contentFormat)
        {
            var path = CreateCscRsp(string.Format(contentFormat, otherOption));

            var actual = PrefabCatalogBuildProvider.GetCscRspDefines(path);

            Assert.That(actual, Is.EqualTo(new[] { "ENABLE_CYBERAGENT_UKAI" }));
        }
    }
}
