// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.TestUtils;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    [Category("Integration")]
    public class NoteActionTest
    {
        [Test]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [CreateScene]
        public async Task ConstructorAndSerialize_WriteSerializedYaml()
        {
            var action = new NoteAction("foo bar");

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "NoteAction");
            Assert.That(yaml[0], Does.Match(@"\!NoteAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
notes: foo bar
"));
        }
    }
}
