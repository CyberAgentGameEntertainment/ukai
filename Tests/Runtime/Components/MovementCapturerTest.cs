// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions;
using Ukai.TestUtils;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using UnityEngine;

namespace Ukai.Components
{
    [TestFixture]
    [Category("Integration")]
    public class MovementCapturerTest
    {
        private static readonly GameObjectFinder s_finder = new();

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ParallelReplayableAction.ResetActionId();
            ReplayController.DisposeInstance();
            // Note: Startでインスタンスを保持しているので、テストシーンのロード直後に破棄
        }

        [Test]
        [LoadScene("../../Scenes/MoveOnFieldTest.unity")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task CapturePosition_IsCapturing_CapturedMoveAction()
        {
            var capsuleResult = await s_finder.FindByNameAsync("Capsule", reachable: false);
            var capsule = capsuleResult.GameObject;

            var sut = capsule.AddComponent<MovementCapturer>();
            await Awaitable.NextFrameAsync();

            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);

            sut.CapturePosition();
            await captureController.StopCaptureAsync();

            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "MoveAction");
            Assert.That(yaml, Has.Count.EqualTo(2));
            Assert.That(yaml[0], Does.Match(@"\!MoveAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 0
actionPhase: start
duration: 0
movingObject: \!ReplayableObject
  name: Capsule
  path: /Capsule
position: \[0, 0, 0\]
"));
            Assert.That(yaml[1], Does.Match(@"\!MoveAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: Capture_0002\.png
autoSkippable: false
actionId: 0
actionPhase: end
duration: \d+\.?\d*
movingObject: \!ReplayableObject
  name: Capsule
  path: /Capsule
position: \[-?\d+\.?\d*, -?\d+\.?\d*, -?\d+\.?\d*\]
"));
        }

        [Test]
        [LoadScene("../../Scenes/MoveOnFieldTest.unity")]
        public async Task CapturePosition_IsNotCapturing_Skip()
        {
            var capsuleResult = await s_finder.FindByNameAsync("Capsule", reachable: false);
            var capsule = capsuleResult.GameObject;

            var sut = capsule.AddComponent<MovementCapturer>();
            await Awaitable.NextFrameAsync();

            sut.CapturePosition();
            // Not capturing, no error
        }

        [Test]
        [LoadScene("../../Scenes/MoveOnFieldTest.unity")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [Category("IgnoreCI")]
        public async Task Moving_IsCapturing_CapturedMoveAction()
        {
            var capsuleResult = await s_finder.FindByNameAsync("Capsule", reachable: false);
            var capsule = capsuleResult.GameObject;

            var sut = capsule.AddComponent<MovementCapturer>();
            sut.CaptureIntervalSeconds = 2;

            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);

            sut.transform.position = new Vector3(2f, 1f, 3f); // move
            // The capture fires on the component's own interval and is not observable until
            // StopCaptureAsync, so the interval is the only thing there is to wait on.
#pragma warning disable UTF4004
            await Task.Delay(TimeSpan.FromSeconds(sut.CaptureIntervalSeconds * 1.1f)); // wait for capture interval
#pragma warning restore UTF4004

            sut.transform.position = new Vector3(5f, 1f, 7f); // move2
            // The capture fires on the component's own interval and is not observable until
            // StopCaptureAsync, so the interval is the only thing there is to wait on.
#pragma warning disable UTF4004
            await Task.Delay(TimeSpan.FromSeconds(sut.CaptureIntervalSeconds * 1.1f)); // wait for capture interval
#pragma warning restore UTF4004

            await captureController.StopCaptureAsync();

            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "MoveAction");
            Assert.That(yaml, Has.Count.EqualTo(4));
            Assert.That(yaml[0], Does.Match(@"\!MoveAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 0
actionPhase: start
duration: 0
movingObject: \!ReplayableObject
  name: Capsule
  path: /Capsule
position: \[0, 0, 0\]
"));
            Assert.That(yaml[1], Does.Match(@"\!MoveAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: Capture_0002\.png
autoSkippable: false
actionId: 0
actionPhase: end
duration: 2\.?\d*
movingObject: \!ReplayableObject
  name: Capsule
  path: /Capsule
position: \[2, 1, 3\]
")); // Note: move to (2,1,3), duration around 2 seconds

            Assert.That(yaml[3], Does.Match(@"\!MoveAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: Capture_0003\.png
autoSkippable: false
actionId: 1
actionPhase: end
duration: 2\.?\d*
movingObject: \!ReplayableObject
  name: Capsule
  path: /Capsule
position: \[5, 1, 7\]
")); // Note: move to (5,1,7), duration around 2 seconds
        }

        [Test]
        [LoadScene("../../Scenes/MoveOnFieldTest.unity")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task Moving_IsCapturingButDestroy_CapturedMoveAction()
        {
            var capsuleResult = await s_finder.FindByNameAsync("Capsule", reachable: false);
            var capsule = capsuleResult.GameObject;

            var sut = capsule.AddComponent<MovementCapturer>();
            sut.CaptureIntervalSeconds = 2;

            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);

            sut.transform.position = new Vector3(2f, 1f, 3f); // move
            await Awaitable.NextFrameAsync();

            GameObject.Destroy(sut.gameObject);
            await Awaitable.NextFrameAsync();

            await captureController.StopCaptureAsync();

            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "MoveAction");
            Assert.That(yaml, Has.Count.EqualTo(2));
            Assert.That(yaml[0], Does.Match(@"\!MoveAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 0
actionPhase: start
duration: 0
movingObject: \!ReplayableObject
  name: Capsule
  path: /Capsule
position: \[0, 0, 0\]
"));
            Assert.That(yaml[1], Does.Match(@"\!MoveAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: Capture_0002\.png
autoSkippable: false
actionId: 0
actionPhase: end
duration: \d+\.?\d*
movingObject: \!ReplayableObject
  name: Capsule
  path: /Capsule
position: \[2, 1, 3\]
")); // Note: move to (2,1,3), duration around 0 seconds
        }

        [Test]
        [LoadScene("../../Scenes/MoveOnFieldTest.unity")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task Moving_IsCapturingButNotMove_Skip()
        {
            var capsuleResult = await s_finder.FindByNameAsync("Capsule", reachable: false);
            var capsule = capsuleResult.GameObject;

            var sut = capsule.AddComponent<MovementCapturer>();
            sut.CaptureIntervalSeconds = 2;

            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);

            // not move
            // Nothing is expected to happen here, so there is no condition to wait for; the window only
            // gives the code under test its chance to act before the absence is asserted.
#pragma warning disable UTF4004
            await Task.Delay(TimeSpan.FromSeconds(sut.CaptureIntervalSeconds * 1.1f)); // wait for capture interval
#pragma warning restore UTF4004

            await captureController.StopCaptureAsync();

            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "MoveAction");
            Assert.That(yaml, Has.Count.EqualTo(0));
        }

        [Test]
        [LoadScene("../../Scenes/MoveOnFieldTest.unity")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task Moving_IsNotCapturing_Skip()
        {
            var capsuleResult = await s_finder.FindByNameAsync("Capsule", reachable: false);
            var capsule = capsuleResult.GameObject;

            var sut = capsule.AddComponent<MovementCapturer>();
            sut.CaptureIntervalSeconds = 2;

            sut.transform.position = new Vector3(2f, 1f, 3f); // move
            // Nothing is expected to happen here, so there is no condition to wait for; the window only
            // gives the code under test its chance to act before the absence is asserted.
#pragma warning disable UTF4004
            await Task.Delay(TimeSpan.FromSeconds(sut.CaptureIntervalSeconds * 1.1f)); // wait for capture interval
#pragma warning restore UTF4004
            // Not capturing, no error
        }
    }
}
