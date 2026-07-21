// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ukai.ReplayableActions
{
    public class InitializeActionTest
    {
        [Test]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../../Scenes/ButtonTest.unity")]
        // GameView resolution cannot be controlled in a player build, so the captured ScreenWidth/
        // ScreenHeight no longer match the expected WQVGA (400x240). Editor only.
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        public async Task RoundTripTest_SetPrecondition()
        {
            await Awaitable.NextFrameAsync(); // Apply GameView resolution

            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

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
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            Assert.That(replayController.InitialCondition.ScreenWidth, Is.EqualTo(400));
            Assert.That(replayController.InitialCondition.ScreenHeight, Is.EqualTo(240));
            Assert.That(replayController.InitialCondition.ActiveSceneName, Is.EqualTo("ButtonTest"));
            Assert.That(replayController.InitialCondition.FrameCount, Is.EqualTo(frameCount));
            Assert.That(replayController.InitialCondition.UnscaledTime, Is.EqualTo(unscaledTime).Within(0.001));
        }
    }
}
