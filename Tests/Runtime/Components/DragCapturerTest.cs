// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions;
using Ukai.TestUtils;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.Operators;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ukai.Components
{
    [TestFixture]
    [Category("Integration")]
    // Both tests assert a screen-space beginPosition ([50, 50]) that only holds under the VGA
    // GameView resolution. GameView resolution cannot be controlled in a player build, so the
    // captured position reflects the actual player resolution instead. Editor only.
    [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
    [GameViewResolution(GameViewResolution.VGA)]
    public class DragCapturerTest
    {
        private const string TestScene = "../../Scenes/DragCapturerTest.unity";

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ParallelReplayableAction.ResetActionId();
            ReplayController.DisposeInstance();
            // Note: Startでインスタンスを保持しているので、テストシーンのロード直後に破棄
        }

        [Test]
        [LoadScene(TestScene)]
        [TimeScale(10.0f)]
        public async Task Drag_Captured()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);

            var finder = new GameObjectFinder();
            var result = await finder.FindByNameAsync("Image");

            var @operator = new UguiDragAndDropOperator();
            await @operator.OperateAsync(result.GameObject, new Vector2(270f, 190f),
                raycastResult: result.RaycastResult);

            await captureController.StopCaptureAsync();

            var actual = await YamlUtils.ReadActionFromYamlAsync(path, "DragAction");
            Assert.That(actual, Has.Count.EqualTo(2));
            Assert.That(actual[0], Does.Match(@"!DragAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 0
actionPhase: start
duration: 0
dragTarget: !ReplayableObject
  name: Image
  path: /Canvas/Image
beginPosition: \[50, 50\]
endPosition: \[0, 0\]
notes: null
"));
            Assert.That(actual[1], Does.Match(@"!DragAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: Capture_0002\.png
autoSkippable: false
actionId: 0
actionPhase: end
duration: \d+\.\d+
dragTarget: !ReplayableObject
  name: Image
  path: /Canvas/Image
beginPosition: \[50, 50\]
endPosition: \[270, 190\]
notes: null
"));
        }

        [Test]
        [LoadScene(TestScene)]
        public async Task Drag_Cancel_WriteEndEntry()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);

            var finder = new GameObjectFinder();
            var result = await finder.FindByNameAsync("Image");

            var @operator = new UguiDragAndDropOperator();
            _ = @operator.OperateAsync(result.GameObject, new Vector2(270f, 190f),
                raycastResult: result.RaycastResult);
            // The move is interrupted part-way on purpose, and "part-way" is defined by elapsed time
            // rather than by an observable state, so there is no condition to wait for.
#pragma warning disable UTF4004
            await Task.Delay(100);
#pragma warning restore UTF4004
            GameObject.Destroy(result.GameObject);
            await Awaitable.NextFrameAsync();

            await captureController.StopCaptureAsync();

            var actual = await YamlUtils.ReadActionFromYamlAsync(path, "DragAction");
            Assert.That(actual, Has.Count.EqualTo(2));
            Assert.That(actual[0], Does.Match(@"!DragAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 0
actionPhase: start
duration: 0
dragTarget: !ReplayableObject
  name: Image
  path: /Canvas/Image
beginPosition: \[50, 50\]
endPosition: \[0, 0\]
notes: null
"));
            Assert.That(actual[1], Does.Match(@"!DragAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: Capture_0002\.png
autoSkippable: false
actionId: 0
actionPhase: end
duration: \d+\.\d+
dragTarget: !ReplayableObject
  name: Image
  path: /Canvas/Image
beginPosition: \[50, 50\]
endPosition: \[0, 0\]
notes: Drag canceled due to destroy GameObject
"));
        }
    }
}
