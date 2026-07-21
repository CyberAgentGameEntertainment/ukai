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

namespace Ukai.ReplayableActions
{
    [TestFixture]
    [Category("Integration")]
    public class VerifyActiveSceneActionTest
    {
        private const string TestScene = "../../Scenes/ButtonTest.unity";

        [Test]
        [LoadScene(TestScene)]
        public async Task RoundTripTest_NoError()
        {
            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.StopCaptureAsync();

            await Awaitable.WaitForSecondsAsync(0.2f);

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);
        }

        [Test]
        [CreateScene]
        public async Task RoundTripTest_MismatchActiveScene_ThrowException()
        {
            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.StopCaptureAsync();

            await SceneManagerHelper.LoadSceneAsync(TestScene);

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config
            {
                FilePath = path, ShowActionSequenceWindow = false
            };
            var replayController = ReplayController.Instance;

            try
            {
                await replayController.StartReplayAsync(replayConfig);
                Assert.Fail("Should have thrown an exception");
            }
            catch (InvalidDataException e)
            {
                Assert.That(e.Message, Does.StartWith("Active scene mismatch"));
            }
        }
    }
}
