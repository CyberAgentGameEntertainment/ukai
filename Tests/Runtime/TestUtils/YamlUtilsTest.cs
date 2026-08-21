// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using UnityEngine;

namespace Ukai.TestUtils
{
    [TestFixture]
    public class YamlUtilsTest
    {
        // Load the fixture as a TextAsset instead of a project-relative file path. A plain path
        // (Path.GetFullPath under Packages/) resolves against the working directory, which only
        // exists in the Editor; a standalone player throws DirectoryNotFoundException. test-helper
        // copies [LoadAsset] targets into a temporary Resources folder during the player build, so
        // the fixture is available in both Editor and player runs.
        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/YamlUtilsTest.yaml")]
        private TextAsset _testData = null!;

        private string _testDataPath = null!;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            LoadAssetAttribute.LoadAssets(this);
        }

        [SetUp]
        public void SetUp()
        {
            // YamlUtils.ReadActionFromYamlAsync takes a file path, but in a player build the loaded
            // fixture is an in-memory TextAsset with no backing file. Materialize it to a temporary
            // file so the existing path-based API works unchanged in both Editor and player.
            _testDataPath = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(_testDataPath, _testData.text);
        }

        [Test]
        public async Task ReadActionFromYamlAsync_ExistAction_ReturnsAction()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(_testDataPath, "SwipeAction");

            Assert.That(actual[0], Is.EqualTo(@"!SwipeAction
swipeTarget: !ReplayableObject
  name: Scrollbar Vertical
  path: /Canvas/FinderDemo/Scroll View/Scrollbar Vertical
beginPosition: [1837, 780]
endPosition: [1849, 505]
notes: null
frameCount: 5883
unscaledTime: 35.47005
screenshot: Capture_0004.png
duration: 0.5037613
durationFrames: 12
"));
        }

        [Test]
        public async Task ReadActionFromYamlAsync_NotExistAction_ReturnsEmpty()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(_testDataPath, "NotExistAction");
            Assert.That(actual, Is.Empty);
        }

        [Test]
        public async Task ReadActionFromYamlAsync_SingleMatch_ReturnsListWithOneElement()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(_testDataPath, "SwipeAction");

            Assert.That(actual, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task ReadActionFromYamlAsync_MultipleMatches_ReturnsListWithMultipleElements()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(_testDataPath, "ClickAction");

            Assert.That(actual, Has.Count.EqualTo(4));
        }

        [Test]
        public async Task ReadActionFromYamlAsync_MultipleMatches_EachElementContainsOneEntry()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(_testDataPath, "ClickAction");

            Assert.That(actual, Is.All.StartWith("!ClickAction\n"));
        }

        [Test]
        public async Task ReadActionFromYamlAsync_MultipleActionTypes_ReturnsAllMatches()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(_testDataPath, "SwipeAction", "InitializeAction");

            Assert.That(actual, Has.Count.EqualTo(2));
        }
    }
}
