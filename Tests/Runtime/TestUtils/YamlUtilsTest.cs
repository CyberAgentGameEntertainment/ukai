// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Threading.Tasks;
using NUnit.Framework;

namespace Ukai.TestUtils
{
    [TestFixture]
    public class YamlUtilsTest
    {
        private const string TestDataPath = "Packages/jp.co.cyberagent.ukai/Tests/TestData/YamlUtilsTest.yaml";

        [Test]
        public async Task ReadActionFromYamlAsync_ExistAction_ReturnsAction()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(TestDataPath, "SwipeAction");

            Assert.That(actual[0], Is.EqualTo(@"!SwipeAction
swipeTarget: !ReplayableObject
  name: 'Scrollbar Vertical'
  path: '/Canvas/FinderDemo/Scroll View/Scrollbar Vertical'
beginPosition: '[1837, 780]'
endPosition: '[1849, 505]'
notes: """"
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
            var actual = await YamlUtils.ReadActionFromYamlAsync(TestDataPath, "NotExistAction");
            Assert.That(actual, Is.Empty);
        }

        [Test]
        public async Task ReadActionFromYamlAsync_SingleMatch_ReturnsListWithOneElement()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(TestDataPath, "SwipeAction");

            Assert.That(actual, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task ReadActionFromYamlAsync_MultipleMatches_ReturnsListWithMultipleElements()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(TestDataPath, "ClickAction");

            Assert.That(actual, Has.Count.EqualTo(4));
        }

        [Test]
        public async Task ReadActionFromYamlAsync_MultipleMatches_EachElementContainsOneEntry()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(TestDataPath, "ClickAction");

            Assert.That(actual, Is.All.StartWith("!ClickAction\n"));
        }

        [Test]
        public async Task ReadActionFromYamlAsync_MultipleActionTypes_ReturnsAllMatches()
        {
            var actual = await YamlUtils.ReadActionFromYamlAsync(TestDataPath, "SwipeAction", "InitializeAction");

            Assert.That(actual, Has.Count.EqualTo(2));
        }
    }
}
