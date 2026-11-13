// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/IntegrationGuide/DataFormat_ja.md

#nullable enable

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI.Paginators;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Ukai
{
    [TestFixture]
    public class CaptureControllerTest
    {
        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ParallelReplayableAction.ResetActionId();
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
            await controller.StartCaptureAsync(new Config());
            Assert.That(controller.IsCapturing, Is.True);

            await controller.StopCaptureAsync(); // teardown
        }

        [Test]
        public async Task IsCapturing_CaptureStopped_BecomesFalse()
        {
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(new Config());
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

            await controller.StartCaptureAsync(new Config());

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

            await controller.StartCaptureAsync(new Config());
            await controller.StopCaptureAsync();

            Assert.That(spy.WasBeforeStopAsyncCalled, Is.True);
        }

        [Test]
        public async Task StartCaptureAsync_AfterPreviousCaptureStopped_DoesNotReuseActionIdOfPreviousCapture()
        {
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(new Config());
            var previous = new StubParallelActionThatThrowsException();
            await controller.StopCaptureAsync();

            await controller.StartCaptureAsync(new Config());
            var actual = new StubParallelActionThatThrowsException();

            Assert.That(actual.ActionId, Is.Not.EqualTo(previous.ActionId));

            await controller.StopCaptureAsync(); // teardown
        }

        [Test]
        public async Task CaptureActionAsync_WriteSerializedYaml()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(captureConfig);

            var gameObject = new GameObject("ClickTargetGameObject");
            var action = new ClickAction(gameObject, new Vector2(2f, 3f), "foo bar");
            await controller.CaptureActionAsync(action, false);
            await controller.StopCaptureAsync();

            var yaml = await File.ReadAllTextAsync(path);
            Assert.That(yaml, Does.Match(@"---
\!InitializeAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: Capture_0001\.png
autoSkippable: false
schemaVersion: 6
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
---
\!VerifyActiveSceneAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
activeSceneName: .+
---
\!ClickAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
clickTarget: \!ReplayableObject
  name: ClickTargetGameObject
  path: /ClickTargetGameObject
clickPosition: \[2, 3\]
notes: foo bar
paginator: null
"));
// Note: 抽象を指定しているのでタグの形で型が出力されている（ClickAction, Button）
// Note: Vector2はUnityResolverで処理される（flow sequence [x, y] として出力される）
// Note: 終端に改行が入る
// Note: VYaml ではシングルクォートで囲まれない、配列は flow sequence として [x, y] で出力される
        }

        [Test]
        [Category("Acceptance")]
        public async Task CaptureActionAsync_AutoSkippableIsTrue_WritesAutoSkippableTrue()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(new Config { OutputPath = path });

            var action = new NoteAction(string.Empty) { AutoSkippable = true };
            await controller.CaptureActionAsync(action, false);
            await controller.StopCaptureAsync();

            var actual = await YamlUtils.ReadActionFromYamlAsync(path, nameof(NoteAction));
            Assert.That(actual[0], Does.Match(@"(^|\n)autoSkippable: true\n"));
        }

        [Test]
        [Category("Acceptance")]
        public async Task CaptureActionAsync_AutoSkippableIsFalse_WritesAutoSkippableFalse()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(new Config { OutputPath = path });

            var action = new NoteAction(string.Empty) { AutoSkippable = false };
            await controller.CaptureActionAsync(action, false);
            await controller.StopCaptureAsync();

            var actual = await YamlUtils.ReadActionFromYamlAsync(path, nameof(NoteAction));
            Assert.That(actual[0], Does.Match(@"(^|\n)autoSkippable: false\n"));
        }

        [Test]
        public async Task CaptureActionAsync_BeyondTheAssembly_WriteSerializedYaml()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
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
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
clickTarget: \!ReplayableObject
  name: ClickTargetGameObject
  path: /ClickTargetGameObject
clickPosition: \[2, 3\]
notes: baz qux
paginator: null
"));
        }

        [Test]
        public async Task CaptureActionAsync_ParallelAction_WriteSerializedYaml()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(captureConfig);

            // Start: pointer down
            var gameObject = new GameObject("ClickTargetGameObject");
            var action = new DragAction(gameObject, new Vector2(2f, 3f), "foo bar");
            await controller.CaptureActionAsync(action, false);
            // The elapsed time is the value under test: Duration is the wall clock between the action's
            // construction and CreateEndAction, so there is no transition to wait for.
#pragma warning disable UTF4004
            await Awaitable.WaitForSecondsAsync(0.2f);
#pragma warning restore UTF4004

            // End: pointer up
            await controller.CaptureActionAsync(action.CreateEndAction(new Vector2(10f, 20f), "foo bar baz"), false);
            await controller.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, nameof(DragAction));
            Assert.That(yaml, Has.Count.EqualTo(2));
            Assert.That(yaml[0], Does.Match(@"\!DragAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 0
actionPhase: start
duration: 0
dragTarget: \!ReplayableObject
  name: ClickTargetGameObject
  path: /ClickTargetGameObject
beginPosition: \[2, 3\]
endPosition: \[0, 0\]
notes: foo bar
"));
            Assert.That(yaml[1], Does.Match(@"\!DragAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 0
actionPhase: end
duration: \d+\.\d+
dragTarget: \!ReplayableObject
  name: ClickTargetGameObject
  path: /ClickTargetGameObject
beginPosition: \[2, 3\]
endPosition: \[10, 20\]
notes: foo bar baz
"));
        }

        [Test]
        public async Task CaptureActionAsync_ParallelActionNested_WriteSerializedYaml()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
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
            // The elapsed time is the value under test: Duration is the wall clock between the action's
            // construction and CreateEndAction, so there is no transition to wait for.
#pragma warning disable UTF4004
            await Awaitable.WaitForSecondsAsync(0.2f);
#pragma warning restore UTF4004
            await controller.CaptureActionAsync(action2.CreateEndAction(new Vector2(10f, 20f)), false);

            // End: pointer up 1
            // The elapsed time is the value under test: Duration is the wall clock between the action's
            // construction and CreateEndAction, so there is no transition to wait for.
#pragma warning disable UTF4004
            await Awaitable.WaitForSecondsAsync(0.2f);
#pragma warning restore UTF4004
            await controller.CaptureActionAsync(action.CreateEndAction(new Vector2(30f, 40f)), false);
            await controller.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, nameof(DragAction));
            Assert.That(yaml, Has.Count.EqualTo(4));
            Assert.That(yaml[0], Does.Match(@"\!DragAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 0
actionPhase: start
duration: 0
dragTarget: \!ReplayableObject
  name: ClickTargetGameObject
  path: /ClickTargetGameObject
beginPosition: \[2, 3\]
endPosition: \[0, 0\]
notes: null
"));
            Assert.That(yaml[1], Does.Match(@"\!DragAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 1
actionPhase: start
duration: 0
dragTarget: \!ReplayableObject
  name: ClickTarget2
  path: /ClickTarget2
beginPosition: \[4, 5\]
endPosition: \[0, 0\]
notes: null
"));
            Assert.That(yaml[2], Does.Match(@"\!DragAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 1
actionPhase: end
duration: \d+\.\d+
dragTarget: \!ReplayableObject
  name: ClickTarget2
  path: /ClickTarget2
beginPosition: \[4, 5\]
endPosition: \[10, 20\]
notes: null
"));
            Assert.That(yaml[3], Does.Match(@"\!DragAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
actionId: 0
actionPhase: end
duration: \d+\.\d+
dragTarget: \!ReplayableObject
  name: ClickTargetGameObject
  path: /ClickTargetGameObject
beginPosition: \[2, 3\]
endPosition: \[30, 40\]
notes: null
"));
        }

        [Test]
        public async Task CaptureActionAsync_EndOfParallelActionStartedWhileNotCapturing_WritesNothing()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            captureConfig.ReplayableTypes.Add(typeof(StubParallelActionThatThrowsException));
            var controller = CaptureController.Instance;
            var action = new StubParallelActionThatThrowsException();
            await controller.CaptureActionAsync(action, false); // not capturing

            await controller.StartCaptureAsync(captureConfig);
            await controller.CaptureActionAsync(action.CreateEndAction(), false);
            await controller.StopCaptureAsync();

            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, nameof(StubParallelActionThatThrowsException));
            Assert.That(yaml, Is.Empty);
        }

        [Test]
        public async Task CaptureActionAsync_CancelOfParallelActionStartedWhileNotCapturing_WritesNothing()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            captureConfig.ReplayableTypes.Add(typeof(StubParallelActionThatThrowsException));
            var controller = CaptureController.Instance;
            var action = new StubParallelActionThatThrowsException();
            await controller.CaptureActionAsync(action, false); // not capturing

            await controller.StartCaptureAsync(captureConfig);
            await controller.CaptureActionAsync(action.CreateCancelAction(), false);
            await controller.StopCaptureAsync();

            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, nameof(StubParallelActionThatThrowsException));
            Assert.That(yaml, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        public async Task CaptureActionAsync_CancelOfParallelActionStartedInSameCapture_WritesStartAndCancel()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            captureConfig.ReplayableTypes.Add(typeof(StubParallelActionThatThrowsException));
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(captureConfig);

            var action = new StubParallelActionThatThrowsException();
            await controller.CaptureActionAsync(action, false);
            await controller.CaptureActionAsync(action.CreateCancelAction(), false);
            await controller.StopCaptureAsync();

            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, nameof(StubParallelActionThatThrowsException));
            Assert.That(yaml, Has.Count.EqualTo(2));
            Assert.That(yaml[0], Does.Contain("actionId: 0\nactionPhase: start\n"), "start entry");
            Assert.That(yaml[1], Does.Contain("actionId: 0\nactionPhase: cancel\n"), "cancel entry");
        }

        private static readonly TestCaseData[] s_closingActionCases =
        {
            new TestCaseData((Func<ParallelReplayableAction, ParallelReplayableAction>)(x => x.CreateEndAction()))
                .SetName("{m}(End)"),
            new TestCaseData((Func<ParallelReplayableAction, ParallelReplayableAction>)(x => x.CreateCancelAction()))
                .SetName("{m}(Cancel)")
        };

        [TestCaseSource(nameof(s_closingActionCases))]
        [Category("Acceptance")]
        public async Task CaptureActionAsync_ParallelActionStartedInPreviousCapture_DoesNotWriteToCurrentCapture(
            Func<ParallelReplayableAction, ParallelReplayableAction> createClosingAction)
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            captureConfig.ReplayableTypes.Add(typeof(StubParallelActionThatThrowsException));
            var previousCaptureConfig = new Config();
            previousCaptureConfig.ReplayableTypes.Add(typeof(StubParallelActionThatThrowsException));
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(previousCaptureConfig);
            var action = new StubParallelActionThatThrowsException();
            await controller.CaptureActionAsync(action, false);
            await controller.StopCaptureAsync();

            await controller.StartCaptureAsync(captureConfig);
            await controller.CaptureActionAsync(createClosingAction(action), false);
            await controller.StopCaptureAsync();

            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, nameof(StubParallelActionThatThrowsException));
            Assert.That(yaml, Is.Empty);
        }

        [TestCaseSource(nameof(s_closingActionCases))]
        [Category("Acceptance")]
        public async Task CaptureActionAsync_ParallelActionStartedBeforeAnotherChannelStarted_WritesOnlyToFirstChannel(
            Func<ParallelReplayableAction, ParallelReplayableAction> createClosingAction)
        {
            var config0 = CreateChannelConfig(0);
            var config1 = CreateChannelConfig(1);
            config0.ReplayableTypes.Add(typeof(StubParallelActionThatThrowsException));
            config1.ReplayableTypes.Add(typeof(StubParallelActionThatThrowsException));
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(config0);
            var action = new StubParallelActionThatThrowsException();
            await controller.CaptureActionAsync(action, false); // write to channel 0 only

            await controller.StartCaptureAsync(config1);
            await controller.CaptureActionAsync(createClosingAction(action), false);
            await controller.StopCaptureAsync(channel: 1);
            await controller.StopCaptureAsync(channel: 0);

            var yaml0 = await YamlUtils.ReadActionFromYamlAsync(config0.OutputPath,
                nameof(StubParallelActionThatThrowsException));
            var yaml1 = await YamlUtils.ReadActionFromYamlAsync(config1.OutputPath,
                nameof(StubParallelActionThatThrowsException));
            Assert.That(yaml0, Has.Count.EqualTo(2), "channel 0 has start and closing entries");
            Assert.That(yaml1, Is.Empty, "channel 1 has no entry");
        }

        [Test]
        public async Task CaptureActionAsync_MultipleChannels_WritesToAllChannels()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new Config { OutputPath = path0, Channel = 0 };
            var config1 = new Config { OutputPath = path1, Channel = 1 };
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
        [Category("Acceptance")]
        public async Task CaptureActionAsync_StartCaptureAsyncIssuedWhileWriting_NewChannelOpensAfterWrite()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new Config { OutputPath = path0, Channel = 0 };
            var config1 = new Config { OutputPath = path1, Channel = 1 };
            var controller = CaptureController.Instance;
            var action = new NoteAction("test note");

            await controller.StartCaptureAsync(config0);

            var writing = controller.CaptureActionAsync(action); // suspends while writing to channel 0
            await controller.StartCaptureAsync(config1);         // opens another channel while the write is in flight

            await writing;
            Assert.That(controller.IsCapturingChannel(0), Is.True);
            Assert.That(controller.IsCapturingChannel(1), Is.True);

            // teardown
            await controller.StopCaptureAsync(channel: 0);
            await controller.StopCaptureAsync(channel: 1);

            var yaml0 = await YamlUtils.ReadActionFromYamlAsync(path0, nameof(NoteAction));
            Assert.That(yaml0, Has.Count.EqualTo(1));

            var yaml1 = await YamlUtils.ReadActionFromYamlAsync(path1, nameof(NoteAction));
            Assert.That(yaml1, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        [Category("Acceptance")]
        public async Task CaptureActionAsync_StopCaptureAsyncIssuedWhileWriting_StoppedChannelClosesAfterWrite(
            int stoppedChannel)
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new Config { OutputPath = path0, Channel = 0 };
            var config1 = new Config { OutputPath = path1, Channel = 1 };
            var controller = CaptureController.Instance;
            var action = new NoteAction("test note");

            await controller.StartCaptureAsync(config0);
            await controller.StartCaptureAsync(config1);

            var writing = controller.CaptureActionAsync(action);        // suspends while writing to channel 0
            await controller.StopCaptureAsync(channel: stoppedChannel); // closes a channel while the write is in flight

            await writing;
            Assert.That(controller.IsCapturingChannel(stoppedChannel), Is.False);

            var remainingChannel = stoppedChannel == 0 ? 1 : 0;
            Assert.That(controller.IsCapturingChannel(remainingChannel), Is.True);

            // teardown
            await controller.StopCaptureAsync(channel: remainingChannel);

            var yaml0 = await YamlUtils.ReadActionFromYamlAsync(path0, nameof(NoteAction));
            Assert.That(yaml0, Has.Count.EqualTo(1));

            var yaml1 = await YamlUtils.ReadActionFromYamlAsync(path1, nameof(NoteAction));
            Assert.That(yaml1, Has.Count.EqualTo(1));
        }

        [Test]
        [Timeout(10000)]
        [Category("Acceptance")]
        public async Task DisposeAsync_WriteInFlight_DisposesAfterTheWriteCompletes()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new Config { OutputPath = path, Channel = 0 };
            var controller = CaptureController.Instance;
            var action = new NoteAction("test note");

            await controller.StartCaptureAsync(config);

            var writing = controller.CaptureActionAsync(action); // suspends while writing to channel 0
            await controller.DisposeAsync();                     // disposes while the write is in flight

            await writing;
            Assert.That(controller.IsCapturing, Is.False);

            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, nameof(NoteAction));
            Assert.That(yaml, Has.Count.EqualTo(1));

            // The counterpart of Dispose_WriteInFlight_KeepsChannelsOpenWithoutFaultingTheWrite: this path
            // waits for the write, so it must not emit the "channels stay open" warning. Unity does not
            // fail a test on an unexpected Warning by itself, so the absence needs asserting.
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        [Timeout(10000)]
        [Category("Acceptance")]
        public async Task StopCaptureAsync_IssuedTwiceForSameChannel_ClosesOnce()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new Config { OutputPath = path, Channel = 0 };
            var controller = CaptureController.Instance;
            var stoppedCount = 0;
            controller.CaptureStopped += (_, _) => stoppedCount++;

            // The stop callback suspends before the channel lock is taken, which is the window in which a
            // second stop passes the lookup that precedes it.
            controller.RegisterStopCallbacks(new FakeCaptureCallbacksCapturingAction());
            LogAssert.Expect(LogType.Warning, "CaptureController: Capture is not in progress on channel 0.");

            await controller.StartCaptureAsync(config);

            var stoppingFirst = controller.StopCaptureAsync(channel: 0);
            var stoppingSecond = controller.StopCaptureAsync(channel: 0); // issued while the first is closing
            await stoppingFirst;
            await stoppingSecond;

            Assert.That(controller.IsCapturingChannel(0), Is.False);
            Assert.That(stoppedCount, Is.EqualTo(1));
        }

        [Test]
        [Timeout(10000)]
        [Category("Acceptance")]
        public async Task StopCaptureAsync_ChannelReopenedWhileStopping_LeavesTheReopenedChannelCapturing()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var reopenedPath = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new Config { OutputPath = path, Channel = 0 };
            var reopenedConfig = new Config { OutputPath = reopenedPath, Channel = 0 };
            var controller = CaptureController.Instance;
            var blocking = new BlockingCaptureStopCallbacks();
            controller.RegisterStopCallbacks(blocking);
            LogAssert.Expect(LogType.Warning, "CaptureController: Capture is not in progress on channel 0.");

            await controller.StartCaptureAsync(config);

            var stoppingBlocked = controller.StopCaptureAsync(channel: 0); // suspends inside the callback
            controller.UnregisterStopCallbacks(blocking);                  // later stops must not block

            await controller.StopCaptureAsync(channel: 0);      // closes the channel the blocked stop still holds
            await controller.StartCaptureAsync(reopenedConfig); // reopens channel 0 with another channel

            blocking.Release();
            await stoppingBlocked;

            Assert.That(controller.IsCapturingChannel(0), Is.True);

            // teardown
            await controller.StopCaptureAsync(channel: 0);
        }

        [Test]
        [Timeout(10000)]
        [Category("Acceptance")]
        public async Task Dispose_WriteInFlight_KeepsChannelsOpenWithoutFaultingTheWrite()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new Config { OutputPath = path, Channel = 0 };
            var controller = CaptureController.Instance;
            LogAssert.Expect(LogType.Warning, "CaptureController: Disposed while a capture write was in flight, " +
                                              "so its channels stay open. Use DisposeAsync to wait for the write.");

            await controller.StartCaptureAsync(config);

            var writing = controller.CaptureActionAsync(new NoteAction("test note"));
            // IDISP007 and IDISP016 describe the very thing under test: the singleton is disposed
            // through the obsolete synchronous path, and stays usable afterwards because that path
            // leaves the channels open. Awaiting DisposeAsync here would silence them and test the
            // other path instead.
#pragma warning disable CS0618, IDISP007, IDISP016
            controller.Dispose(); // the obsolete synchronous path, as the editor initializer calls it
#pragma warning restore CS0618, IDISP007, IDISP016

            await writing;
            Assert.That(controller.IsCapturing, Is.True);

            // teardown
            await controller.DisposeAsync();
        }

        [Test]
        [Timeout(10000)]
        [Category("Acceptance")]
        public async Task DisposeAsync_IssuedTwiceWhileWriting_DisposesOnce()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new Config { OutputPath = path, Channel = 0 };
            var controller = CaptureController.Instance;

            await controller.StartCaptureAsync(config);

            var writing = controller.CaptureActionAsync(new NoteAction("test note"));
            var disposingFirst = controller.DisposeAsync();  // waits for the write
            var disposingSecond = controller.DisposeAsync(); // issued while the first is waiting

            await writing;
            await disposingFirst;
            await disposingSecond;

            Assert.That(controller.IsCapturing, Is.False);
        }

        [Test]
        [Timeout(10000)]
        [Category("Acceptance")]
        public async Task StartCaptureAsync_IssuedTwiceForSameChannelWhileWriting_ThrowsInvalidOperationException()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var path2 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new Config { OutputPath = path0, Channel = 0 };
            var config1 = new Config { OutputPath = path1, Channel = 1 };
            var config2 = new Config { OutputPath = path2, Channel = 1 };
            var controller = CaptureController.Instance;

            await controller.StartCaptureAsync(config0);

            var writing = controller.CaptureActionAsync(new NoteAction("test note")); // holds the channel lock
            var startingFirst = controller.StartCaptureAsync(config1); // waits for the write
            var startingSecond = controller.StartCaptureAsync(config2); // same channel, waits behind the first

            await writing;
            await startingFirst;

            var exception = await AsyncAssert.CatchAsync<InvalidOperationException>(() => startingSecond);
            Assert.That(exception, Is.Not.Null);
            Assert.That(exception!.Message, Does.Contain("already in progress on channel 1"));
            Assert.That(File.Exists(path2), Is.False, "the losing start must not have opened an output file");

            // teardown
            await controller.StopCaptureAsync(channel: 0);
            await controller.StopCaptureAsync(channel: 1);
        }

        [Test]
        // 30 s rather than the 5 s of its siblings: this test does the most capture work of them, and the CI
        // Editor (code coverage under xvfb) runs this fixture up to ~130x slower than a local Editor, which
        // pushes it past 5 s without any hang.
        [Timeout(30000)]
        public async Task CaptureActionAsync_TwoWritesOverlap_BothActionsAreWrittenToEveryChannel()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new Config { OutputPath = path0, Channel = 0 };
            var config1 = new Config { OutputPath = path1, Channel = 1 };
            var controller = CaptureController.Instance;

            await controller.StartCaptureAsync(config0);
            await controller.StartCaptureAsync(config1);

            var writingFirst = controller.CaptureActionAsync(new NoteAction("first"));
            var writingSecond = controller.CaptureActionAsync(new NoteAction("second"));
            await writingFirst;
            await writingSecond;

            await controller.StopCaptureAsync(channel: 0);
            await controller.StopCaptureAsync(channel: 1);

            var yaml0 = await YamlUtils.ReadActionFromYamlAsync(path0, nameof(NoteAction));
            Assert.That(yaml0, Has.Count.EqualTo(2));

            var yaml1 = await YamlUtils.ReadActionFromYamlAsync(path1, nameof(NoteAction));
            Assert.That(yaml1, Has.Count.EqualTo(2));
        }

        [Test]
        [Timeout(10000)]
        public async Task StartCaptureAsync_AfterStartCallbackCapturesAction_ActionFollowsInitializeAction()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new Config { OutputPath = path, Channel = 0 };
            var controller = CaptureController.Instance;
            controller.RegisterStartCallbacks(new FakeCaptureCallbacksCapturingAction());

            await controller.StartCaptureAsync(config);
            await controller.StopCaptureAsync(channel: 0);

            var entries = await YamlUtils.ReadActionFromYamlAsync(path, nameof(InitializeAction), nameof(NoteAction));
            Assert.That(entries, Has.Count.EqualTo(2));
            Assert.That(entries[0], Does.StartWith($"!{nameof(InitializeAction)}"));
            Assert.That(entries[1], Does.StartWith($"!{nameof(NoteAction)}"));
        }

        [Test]
        [Timeout(10000)]
        public async Task StopCaptureAsync_BeforeStopCallbackCapturesAction_ActionIsWrittenBeforeClose()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new Config { OutputPath = path, Channel = 0 };
            var controller = CaptureController.Instance;
            controller.RegisterStopCallbacks(new FakeCaptureCallbacksCapturingAction());

            await controller.StartCaptureAsync(config);
            await controller.StopCaptureAsync(channel: 0);

            Assert.That(controller.IsCapturingChannel(0), Is.False);

            var entries = await YamlUtils.ReadActionFromYamlAsync(path, nameof(NoteAction));
            Assert.That(entries, Has.Count.EqualTo(1));
        }

        [Test]
        // The resolution itself does not matter here; ScreenshotHelper just requires a GameView to
        // exist when run in batch mode, which this attribute provides as a side effect.
        [GameViewResolution(GameViewResolution.WQVGA)]
        [Timeout(10000)]
        // Screenshot writes are fire-and-forget (see CaptureController.CaptureActionAsync) and are not
        // bounded by the test that started them, so a slow write left over from a preceding test can
        // still be in flight here, delaying this test's own screenshots and cascading into a timeout.
        [Category("IgnoreCI")]
        public async Task CaptureActionAsync_MultipleChannelsWithScreenshots_WritesWithScreenshots()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new Config
                { OutputPath = path0, TakeScreenshot = true, Channel = 0 };
            var config1 = new Config
                { OutputPath = path1, TakeScreenshot = true, Channel = 1 };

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
            // CaptureActionAsync fires the screenshot write without awaiting it (see
            // CaptureController.CaptureActionAsync), so poll for the files instead of a fixed sleep.
            await UniTask.WaitUntil(() => screenshotDir0.Exists && screenshotDir0.EnumerateFiles().Count() >= 4);
            await UniTask.WaitUntil(() => screenshotDir1.Exists && screenshotDir1.EnumerateFiles().Count() >= 2);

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
        // The resolution itself does not matter here; ScreenshotHelper just requires a GameView to
        // exist when run in batch mode, which this attribute provides as a side effect.
        [GameViewResolution(GameViewResolution.WQVGA)]
        [Timeout(10000)]
        // Screenshot writes are fire-and-forget (see CaptureController.CaptureActionAsync) and are not
        // bounded by the test that started them, so a slow write left over from a preceding test can
        // still be in flight here, delaying this test's own screenshots and cascading into a timeout.
        [Category("IgnoreCI")]
        public async Task CaptureActionAsync_MultipleChannelsWithOneScreenshots_WritesWithScreenshots()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new Config
                { OutputPath = path0, TakeScreenshot = false, Channel = 0 };
            var config1 = new Config
                { OutputPath = path1, TakeScreenshot = true, Channel = 1 };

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
            // CaptureActionAsync fires the screenshot write without awaiting it (see
            // CaptureController.CaptureActionAsync), so poll for the files instead of a fixed sleep.
            await UniTask.WaitUntil(() => screenshotDir1.Exists && screenshotDir1.EnumerateFiles().Count() >= 2);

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
            var config = new Config { Channel = 0 };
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
            var config = new Config { Channel = 0 };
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
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task StopCaptureAsync_Always_DoesNotShowMetadataDialog()
        {
            UI.UkaiCanvas.DisposeInstance();
            var config = new Config();
            await CaptureController.Instance.StartCaptureAsync(config);

            await CaptureController.Instance.StopCaptureAsync();
            await Awaitable.NextFrameAsync();

#if UNITY_6000_4_OR_NEWER
            var titleFields = UnityEngine.Object.FindObjectsByType<InputField>(FindObjectsInactive.Exclude);
#else
            var titleFields = UnityEngine.Object.FindObjectsByType<InputField>(FindObjectsSortMode.None);
#endif
            var hasTitle = titleFields.Any(f => f.name == "Title");
            Assert.That(hasTitle, Is.False, "MetadataDialog must not be shown by StopCaptureAsync");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task StopCaptureAsync_FiresCaptureStoppedEvent_WithFinalizedMetadata()
        {
            var capturedChannel = -1;
            Metadata? capturedMetadata = null;

            CaptureController.Instance.CaptureStopped += (ch, meta) =>
            {
                capturedChannel = ch;
                capturedMetadata = meta;
            };

            var config = new Config { Channel = 0 };
            await CaptureController.Instance.StartCaptureAsync(config);
            await CaptureController.Instance.StopCaptureAsync(channel: 0);

            Assert.That(capturedChannel, Is.EqualTo(0));
            Assert.That(capturedMetadata, Is.Not.Null);
            Assert.That(capturedMetadata.LastActiveSceneName, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public async Task IsCapturing_MultipleChannelsStarted_BecomesTrue()
        {
            var path0 = PathHelper.CreateTemporaryFilePath("yaml");
            var path1 = PathHelper.CreateTemporaryFilePath("yaml");
            var config0 = new Config { OutputPath = path0, Channel = 0 };
            var config1 = new Config { OutputPath = path1, Channel = 1 };
            var controller = CaptureController.Instance;

            await controller.StartCaptureAsync(config0);
            await controller.StartCaptureAsync(config1);
            Assert.That(controller.IsCapturing, Is.True);

            await controller.StopCaptureAsync(channel: 0);
            Assert.That(controller.IsCapturing, Is.True);

            await controller.StopCaptureAsync(channel: 1);
            Assert.That(controller.IsCapturing, Is.False);
        }

        // --- PaginatorPool ---

        private static Config CreateChannelConfig(int channel) =>
            new Config { OutputPath = PathHelper.CreateTemporaryFilePath("yaml"), Channel = channel };

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public void PaginatorPool_NotCapturing_RentsDefaultPaginators()
        {
            var scrollRect = new GameObject().AddComponent<ScrollRect>();
            scrollRect.content = new GameObject().AddComponent<RectTransform>();
            var scrollbar = new GameObject().AddComponent<Scrollbar>();

            var actual = CaptureController.Instance.PaginatorPool;

            Assert.That(actual.Rent(scrollRect), Is.TypeOf<UguiScrollRectPaginator>());
            Assert.That(actual.Rent(scrollbar), Is.TypeOf<UguiScrollbarPaginator>());
        }

        [Test]
        [Category("Acceptance")]
        public async Task PaginatorPool_Capturing_IsCapturingChannelConfigPool()
        {
            var config = CreateChannelConfig(0);
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(config);

            var actual = controller.PaginatorPool;
            await controller.StopCaptureAsync(); // teardown

            Assert.That(actual, Is.Not.Null.And.SameAs(config.PaginatorPool));
        }

        [Test]
        [Category("Acceptance")]
        public async Task PaginatorPool_HigherChannelStartedBeforeLowerChannel_IsLowestChannelConfigPool()
        {
            var config0 = CreateChannelConfig(0);
            var config1 = CreateChannelConfig(1);
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(config1);
            await controller.StartCaptureAsync(config0);

            var actual = controller.PaginatorPool;
            await controller.StopCaptureAsync(channel: 0); // teardown
            await controller.StopCaptureAsync(channel: 1);

            Assert.That(actual, Is.Not.Null.And.SameAs(config0.PaginatorPool));
        }

        [Test]
        public async Task PaginatorPool_LowestChannelStopped_IsRemainingChannelConfigPool()
        {
            var config0 = CreateChannelConfig(0);
            var config1 = CreateChannelConfig(1);
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(config0);
            await controller.StartCaptureAsync(config1);
            await controller.StopCaptureAsync(channel: 0);

            var actual = controller.PaginatorPool;
            await controller.StopCaptureAsync(channel: 1); // teardown

            Assert.That(actual, Is.Not.Null.And.SameAs(config1.PaginatorPool));
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task PaginatorPool_AllChannelsStopped_RentsDefaultPaginators()
        {
            var scrollRect = new GameObject().AddComponent<ScrollRect>();
            scrollRect.content = new GameObject().AddComponent<RectTransform>();
            var config = CreateChannelConfig(0);
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(config);
            await controller.StopCaptureAsync();

            var actual = controller.PaginatorPool;

            Assert.That(actual, Is.Not.SameAs(config.PaginatorPool));
            Assert.That(actual.Rent(scrollRect), Is.TypeOf<UguiScrollRectPaginator>());
        }

        [Test]
        [Category("Acceptance")]
        public async Task PaginatorPool_SameChannelStartFailed_IsExistingChannelConfigPool()
        {
            var firstConfig = CreateChannelConfig(0);
            var secondConfig = CreateChannelConfig(0);
            var controller = CaptureController.Instance;
            await controller.StartCaptureAsync(firstConfig);
            try
            {
                await controller.StartCaptureAsync(secondConfig);
            }
            catch (InvalidOperationException)
            {
                // expected: channel 0 is already capturing
            }

            var actual = controller.PaginatorPool;
            await controller.StopCaptureAsync(); // teardown

            Assert.That(actual, Is.Not.Null.And.SameAs(firstConfig.PaginatorPool));
        }
    }
}
