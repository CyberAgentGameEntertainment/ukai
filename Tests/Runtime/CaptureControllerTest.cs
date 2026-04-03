using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Utils;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using UnityEngine;

namespace Ukai
{
    [TestFixture]
    public class CaptureControllerTest
    {
        [SetUp]
        public void SetUp()
        {
            CaptureController.DisposeInstance();
            ParallelActionHelper.ResetActionId();
        }

        [Test]
        public void Instance_ShouldReturnSingletonInstance()
        {
            var instance1 = CaptureController.Instance;
            var instance2 = CaptureController.Instance;
            Assert.That(instance1, Is.SameAs(instance2));
        }

        [Test]
        public void IsCapturing_InitiallyFalse()
        {
            var controller = CaptureController.Instance;
            Assert.That(controller.IsCapturing, Is.False);
        }

        [Test]
        public async Task IsCapturing_CaptureStarted_BecomesTrue()
        {
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(new CaptureConfig { ShowMetadataDialog = false });
            Assert.That(controller.IsCapturing, Is.True);

            await controller.StopCaptureAsync(); // teardown
        }

        [Test]
        public async Task IsCapturing_CaptureStopped_BecomesFalse()
        {
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(new CaptureConfig { ShowMetadataDialog = false });
            await controller.StopCaptureAsync();
            Assert.That(controller.IsCapturing, Is.False);
        }

        [Test]
        public async Task StartCaptureAsync_CallbacksAfterStartAsync()
        {
            var spy = new SpyCaptureCallbacks();
            var controller = CaptureController.Instance;
            controller.ClearStartCallbacks();
            controller.ClearStopCallbacks();
            controller.RegisterStartCallbacks(spy);
            controller.RegisterStopCallbacks(spy);

            await controller.StartCaptureAsync(new CaptureConfig { ShowMetadataDialog = false });

            Assert.That(spy.WasAfterStartAsyncCalled, Is.True);
            Assert.That(spy.WasBeforeStopAsyncCalled, Is.False);

            // teardown
            await controller.StopCaptureAsync();
        }

        [Test]
        public async Task StopCaptureAsync_CallbacksBeforeStopAsync()
        {
            var spy = new SpyCaptureCallbacks();
            var controller = CaptureController.Instance;
            controller.ClearStartCallbacks();
            controller.ClearStopCallbacks();
            controller.RegisterStopCallbacks(spy);

            await controller.StartCaptureAsync(new CaptureConfig { ShowMetadataDialog = false });
            await controller.StopCaptureAsync();

            Assert.That(spy.WasBeforeStopAsyncCalled, Is.True);
        }

        [Test]
        public async Task CaptureActionAsync_WriteSerializedYaml()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(captureConfig);

            var gameObject = new GameObject("ClickTargetGameObject");
            var action = new ClickAction(gameObject, new Vector2(2f, 3f), "foo bar");
            await controller.CaptureActionAsync(action, false);
            await controller.StopCaptureAsync();

            var yaml = await File.ReadAllTextAsync(path);
            Assert.That(yaml, Does.Match(@"---
\!InitializeAction
schemaVersion: 5
captureDateTime: .+
deviceUniqueIdentifier: .+
deviceName: .+
deviceModel: .+
operatingSystem: .+
screenWidth: \d+
screenHeight: \d+
applicationVersion: .+
unityVersion: .+
activeSceneName: .+
timeoutSeconds: 1
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: Capture_0001\.png
---
\!VerifyActiveSceneAction
activeSceneName: .+
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot:\s
---
\!ClickAction
clickTarget: \!ReplayableObject
  name: 'ClickTargetGameObject'
  path: '/ClickTargetGameObject'
clickPosition: '\[2, 3\]'
notes: 'foo bar'
paginator:\s
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot:\s
"));
// Note: 抽象を指定しているのでタグの形で型が出力されている（ClickAction, Button）
// Note: Vector2はUnityResolverで処理される（配列として扱われている）
// Note: 終端に改行が入る
// Note: YamlDotNetでは順序が異なる、screenshot: "null" は出力されない、配列が''で囲まれる → テストを修正（一致する必要はない）
        }

        [Test]
        public async Task CaptureActionAsync_BeyondTheAssembly_WriteSerializedYaml()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            captureConfig.ReplayableTypes.Add(typeof(FakeClickAction));
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(captureConfig);

            var gameObject = new GameObject("ClickTargetGameObject");
            var action = new FakeClickAction(gameObject, new Vector2(2f, 3f), "baz qux");
            await controller.CaptureActionAsync(action, false);
            await controller.StopCaptureAsync();

            // var yaml = await File.ReadAllTextAsync(path);
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, nameof(FakeClickAction));
            Assert.That(yaml, Has.Count.EqualTo(1));
            Assert.That(yaml[0], Does.Match(@"\!FakeClickAction
clickTarget: \!ReplayableObject
  name: 'ClickTargetGameObject'
  path: '/ClickTargetGameObject'
clickPosition: '\[2, 3\]'
notes: 'baz qux'
paginator:\s
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot:\s
"));
        }

        [Test]
        public async Task CaptureActionAsync_ParallelAction_WriteSerializedYaml()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(captureConfig);

            // Start: pointer down
            var gameObject = new GameObject("ClickTargetGameObject");
            var action = new DragAction(gameObject, new Vector2(2f, 3f), "foo bar");
            await controller.CaptureActionAsync(action, false);
            await Awaitable.WaitForSecondsAsync(0.2f);

            // End: pointer up
            action.EndAction(new Vector2(10f, 20f), "foo bar baz");
            await controller.CaptureActionAsync(action, false);
            await controller.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, nameof(DragAction));
            Assert.That(yaml, Has.Count.EqualTo(2));
            Assert.That(yaml[0], Does.Match(@"\!DragAction
dragTarget: \!ReplayableObject
  name: 'ClickTargetGameObject'
  path: '/ClickTargetGameObject'
beginPosition: '\[2, 3\]'
endPosition: '\[0, 0\]'
notes: 'foo bar'
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot:\s
actionId: 0
actionPhase: Start
duration: 0
"));
            Assert.That(yaml[1], Does.Match(@"\!DragAction
dragTarget: \!ReplayableObject
  name: 'ClickTargetGameObject'
  path: '/ClickTargetGameObject'
beginPosition: '\[2, 3\]'
endPosition: '\[10, 20\]'
notes: 'foo bar baz'
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot:\s
actionId: 0
actionPhase: End
duration: 0\.\d+
"));
        }

        [Test]
        public async Task CaptureActionAsync_ParallelActionNested_WriteSerializedYaml()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(captureConfig);

            // Start: pointer down 1
            var gameObject = new GameObject("ClickTargetGameObject");
            var action = new DragAction(gameObject, new Vector2(2f, 3f));
            await controller.CaptureActionAsync(action, false);

            // Start: pointer down 2
            var gameObject2 = new GameObject("ClickTarget2");
            var action2 = new DragAction(gameObject2, new Vector2(4f, 5f));
            await controller.CaptureActionAsync(action2, false);

            // End: pointer up 2
            await Awaitable.WaitForSecondsAsync(0.2f);
            action2.EndAction(new Vector2(10f, 20f));
            await controller.CaptureActionAsync(action2, false);

            // End: pointer up 1
            await Awaitable.WaitForSecondsAsync(0.2f);
            action.EndAction(new Vector2(30f, 40f));
            await controller.CaptureActionAsync(action, false);
            await controller.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, nameof(DragAction));
            Assert.That(yaml, Has.Count.EqualTo(4));
            Assert.That(yaml[0], Does.Match(@"\!DragAction
dragTarget: \!ReplayableObject
  name: 'ClickTargetGameObject'
  path: '/ClickTargetGameObject'
beginPosition: '\[2, 3\]'
endPosition: '\[0, 0\]'
notes: """"
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot:\s
actionId: 0
actionPhase: Start
duration: 0
"));
            Assert.That(yaml[1], Does.Match(@"\!DragAction
dragTarget: \!ReplayableObject
  name: 'ClickTarget2'
  path: '/ClickTarget2'
beginPosition: '\[4, 5\]'
endPosition: '\[0, 0\]'
notes: """"
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot:\s
actionId: 1
actionPhase: Start
duration: 0
"));
            Assert.That(yaml[2], Does.Match(@"\!DragAction
dragTarget: \!ReplayableObject
  name: 'ClickTarget2'
  path: '/ClickTarget2'
beginPosition: '\[4, 5\]'
endPosition: '\[10, 20\]'
notes: """"
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot:\s
actionId: 1
actionPhase: End
duration: 0\.\d+
"));
            Assert.That(yaml[3], Does.Match(@"\!DragAction
dragTarget: \!ReplayableObject
  name: 'ClickTargetGameObject'
  path: '/ClickTargetGameObject'
beginPosition: '\[2, 3\]'
endPosition: '\[30, 40\]'
notes: """"
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot:\s
actionId: 0
actionPhase: End
duration: 0\.\d+
"));
        }

        [Test]
        public async Task CaptureActionAsync_MultipleChannels_WritesToAllChannels()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new CaptureConfig { OutputPath = path0, ShowMetadataDialog = false, Channel = 0 };
            var config1 = new CaptureConfig { OutputPath = path1, ShowMetadataDialog = false, Channel = 1 };
            var controller = CaptureController.Instance;
            var action = new NoteAction("test note");

            await controller.StartCaptureAsync(config0);
            await controller.CaptureActionAsync(action); // write to channel 0 nly

            await controller.StartCaptureAsync(config1);
            await controller.CaptureActionAsync(action); // write to both channels

            await controller.StopCaptureAsync(channel: 1);
            await controller.CaptureActionAsync(action); // write to channel 0 nly

            await controller.StopCaptureAsync(channel: 0);

            var yaml0 = await YamlUtils.ReadActionFromYamlAsync(path0, nameof(NoteAction));
            Assert.That(yaml0, Has.Count.EqualTo(3));

            var yaml1 = await YamlUtils.ReadActionFromYamlAsync(path1, nameof(NoteAction));
            Assert.That(yaml1, Has.Count.EqualTo(1));
        }

        [Test]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task CaptureActionAsync_MultipleChannelsWithScreenshots_WritesWithScreenshots()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new CaptureConfig
                { OutputPath = path0, ShowMetadataDialog = false, TakeScreenshot = true, Channel = 0 };
            var config1 = new CaptureConfig
                { OutputPath = path1, ShowMetadataDialog = false, TakeScreenshot = true, Channel = 1 };

            var screenshotDir0 = new DirectoryInfo(config0.ScreenshotDirectory);
            if (screenshotDir0.Exists)
            {
                screenshotDir0.Delete(true);
            }

            var screenshotDir1 = new DirectoryInfo(config1.ScreenshotDirectory);
            if (screenshotDir1.Exists)
            {
                screenshotDir1.Delete(true);
            }

            var controller = CaptureController.Instance;
            var action = new NoteAction("test note");

            await controller.StartCaptureAsync(config0);
            await controller.CaptureActionAsync(action); // write to channel 0 nly

            await controller.StartCaptureAsync(config1);
            await controller.CaptureActionAsync(action); // write to both channels

            await controller.StopCaptureAsync(channel: 1);
            await controller.CaptureActionAsync(action); // write to channel 0 nly

            await controller.StopCaptureAsync(channel: 0);
            await Awaitable.WaitForSecondsAsync(1f); // wait for file write

            var yaml0 = await YamlUtils.ReadActionFromYamlAsync(path0, nameof(NoteAction));
            foreach (var yaml in yaml0)
            {
                Assert.That(yaml, Does.Match(@"screenshot: Capture_\d{4}\.png"));
            }

            Assert.That(screenshotDir0.EnumerateFiles().Count(), Is.EqualTo(4)); // initialize + note*3

            var yaml1 = await YamlUtils.ReadActionFromYamlAsync(path1, nameof(NoteAction));
            foreach (var yaml in yaml1)
            {
                Assert.That(yaml, Does.Match(@"screenshot: Capture_\d{4}\.png"));
            }

            Assert.That(screenshotDir1.EnumerateFiles().Count(), Is.EqualTo(2)); // initialize + note
        }

        [Test]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task CaptureActionAsync_MultipleChannelsWithOneScreenshots_WritesWithScreenshots()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new CaptureConfig
                { OutputPath = path0, ShowMetadataDialog = false, TakeScreenshot = false, Channel = 0 };
            var config1 = new CaptureConfig
                { OutputPath = path1, ShowMetadataDialog = false, TakeScreenshot = true, Channel = 1 };

            var screenshotDir0 = new DirectoryInfo(config0.ScreenshotDirectory);
            if (screenshotDir0.Exists)
            {
                screenshotDir0.Delete(true);
            }

            var screenshotDir1 = new DirectoryInfo(config1.ScreenshotDirectory);
            if (screenshotDir1.Exists)
            {
                screenshotDir1.Delete(true);
            }

            var controller = CaptureController.Instance;
            var action = new NoteAction("test note");

            await controller.StartCaptureAsync(config0);
            await controller.CaptureActionAsync(action); // write to channel 0 nly

            await controller.StartCaptureAsync(config1);
            await controller.CaptureActionAsync(action); // write to both channels

            await controller.StopCaptureAsync(channel: 1);
            await controller.CaptureActionAsync(action); // write to channel 0 nly

            await controller.StopCaptureAsync(channel: 0);
            await Awaitable.WaitForSecondsAsync(1f); // wait for file write

            var yaml0 = await YamlUtils.ReadActionFromYamlAsync(path0, nameof(NoteAction));
            foreach (var yaml in yaml0)
            {
                Assert.That(yaml, Does.Not.Match(@"screenshot: Capture_\d{4}\.png"));
            }

            Assert.That(screenshotDir0.EnumerateFiles().Count(), Is.EqualTo(0));

            var yaml1 = await YamlUtils.ReadActionFromYamlAsync(path1, nameof(NoteAction));
            foreach (var yaml in yaml1)
            {
                Assert.That(yaml, Does.Match(@"screenshot: Capture_\d{4}\.png"));
            }

            Assert.That(screenshotDir1.EnumerateFiles().Count(), Is.EqualTo(2)); // initialize + note
        }

        [Test]
        public async Task StartCaptureAsync_SameChannelOpen_ThrowsException()
        {
            var config = new CaptureConfig { Channel = 0, ShowMetadataDialog = false };
            var controller = CaptureController.Instance;

            await controller.StartCaptureAsync(config);

            try
            {
                await controller.StartCaptureAsync(config);
                Assert.Fail("Expected InvalidOperationException to be thrown");
            }
            catch (InvalidOperationException expectedException)
            {
                Assert.That(expectedException.Message, Does.Contain("already in progress on channel 0"));
            }

            // teardown
            await controller.StopCaptureAsync(channel: 0);
        }

        [Test]
        public async Task StopCaptureAsync_SpecifyNotOpenChannel_ThrowsException()
        {
            var config = new CaptureConfig { Channel = 0, ShowMetadataDialog = false };
            var controller = CaptureController.Instance;

            await controller.StartCaptureAsync(config);

            try
            {
                await controller.StopCaptureAsync(channel: 1); // not opened
                Assert.Fail("Expected InvalidOperationException to be thrown");
            }
            catch (InvalidOperationException expectedException)
            {
                Assert.That(expectedException.Message, Does.Contain("Capture is not in progress on channel 1"));
            }

            // teardown
            await controller.StopCaptureAsync(channel: 0);
        }

        [Test]
        public async Task IsCapturing_MultipleChannelsStarted_BecomesTrue()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new CaptureConfig { OutputPath = path0, ShowMetadataDialog = false, Channel = 0 };
            var config1 = new CaptureConfig { OutputPath = path1, ShowMetadataDialog = false, Channel = 1 };
            var controller = CaptureController.Instance;

            await controller.StartCaptureAsync(config0);
            await controller.StartCaptureAsync(config1);
            Assert.That(controller.IsCapturing, Is.True);

            await controller.StopCaptureAsync(channel: 0);
            Assert.That(controller.IsCapturing, Is.True);

            await controller.StopCaptureAsync(channel: 1);
            Assert.That(controller.IsCapturing, Is.False);
        }
    }
}
