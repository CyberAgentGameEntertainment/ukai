// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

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
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "NoteAction");
            Assert.That(yaml[0], Does.Match(@"\!NoteAction
notes: foo bar
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
"));
        }

        [Test]
        [MaxTime(5000)] // if show error dialog, delay 7 seconds
        public async Task RoundTripTest_DoesNothing()
        {
            var action = new NoteAction("foo bar");

            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new ReplayConfig { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            // No assertion because NoteAction does nothing during replays.
        }
    }
}
