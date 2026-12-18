// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/Design/Replay_ja.md

#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using UnityEngine;
using DelayType = Ukai.ReplayableActions.DelayType;

namespace Ukai.Internals
{
    [TestFixture]
    public class DelayerTest
    {
        private float _timeScaleBeforeTest;

        [SetUp]
        public void SetUp()
        {
            _timeScaleBeforeTest = Time.timeScale;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScaleBeforeTest;
        }

        private static ReplayableAction CreateFakeAction(int frameCount = 0, float timestamp = 0f,
            DelayType delayType = DelayType.DelayBeforeAction)
        {
            return new DummyAction(delayType)
            {
                FrameCount = frameCount, UnscaledTime = timestamp
            };
        }

        private static MultiFrameReplayableAction CreateFakeMultiFrameAction(int frameCount = 0,
            float timestamp = 0f, float duration = 0f, int durationFrames = 0,
            DelayType delayType = DelayType.DelayBeforeAction)
        {
            return new DummyMultiFrameAction(delayType)
            {
                FrameCount = frameCount, UnscaledTime = timestamp, Duration = duration, DurationFrames = durationFrames
            };
        }

        [Test]
        public void Constructor_WithoutLastAction_CreateInstance()
        {
            var sut = new Delayer(DelayMode.NoDelay, true, new MockReplayStateController());

            Assert.That(sut._lastFrameCount, Is.EqualTo(0));
            Assert.That(sut._lastTimestamp, Is.EqualTo(0f));
        }

        [Test]
        public async Task WaitForNextActionAsync_NoDelayMode_NoDelay()
        {
            var sut = new Delayer(DelayMode.NoDelay, true, new MockReplayStateController());
            var nextAction = CreateFakeAction(3, 4.5f);

            var startFrame = Time.frameCount;
            await sut.WaitForNextActionAsync(nextAction);
            var endFrame = Time.frameCount;

            Assert.That(endFrame - startFrame, Is.EqualTo(0).Or.EqualTo(1));
        }

        [Test]
        public async Task WaitForNextActionAsync_FrameDelayMode_ZeroFrameDifference_NoDelay()
        {
            var sut = new Delayer(DelayMode.DelayByFrameCount, true, new MockReplayStateController())
                { _lastFrameCount = 3 };
            var nextAction = CreateFakeAction(frameCount: 3, timestamp: 9999f); // timestamp is dummy value

            var startFrame = Time.frameCount;
            await sut.WaitForNextActionAsync(nextAction);
            var endFrame = Time.frameCount;

            Assert.That(endFrame - startFrame, Is.EqualTo(0));
        }

        [Test]
        public async Task WaitForNextActionAsync_FrameDelayMode_NegativeFrameDifference_NoDelay()
        {
            var sut = new Delayer(DelayMode.DelayByFrameCount, true, new MockReplayStateController())
                { _lastFrameCount = 7 };
            var nextAction = CreateFakeAction(3);

            var startFrame = Time.frameCount;
            await sut.WaitForNextActionAsync(nextAction);
            var endFrame = Time.frameCount;

            Assert.That(endFrame - startFrame, Is.EqualTo(0));
        }

        [Test]
        public async Task WaitForNextActionAsync_FrameDelayMode_PositiveFrameDifference_DelaysCorrectly()
        {
            var sut = new Delayer(DelayMode.DelayByFrameCount, true, new MockReplayStateController())
                { _lastFrameCount = 3 };
            var nextAction = CreateFakeAction(7);

            var startFrame = Time.frameCount;
            await sut.WaitForNextActionAsync(nextAction);
            var endFrame = Time.frameCount;

            Assert.That(endFrame - startFrame, Is.EqualTo(4));
        }

        [Test]
        public async Task WaitForNextActionAsync_FrameDelayMode_MultiFrameAction_DelaysCorrectly()
        {
            var sut = new Delayer(DelayMode.DelayByFrameCount, true, new MockReplayStateController())
                { _lastFrameCount = 3 };
            var nextAction =
                CreateFakeMultiFrameAction(frameCount: 10, timestamp: 9999f,
                    durationFrames: 5, duration: 999f); // timestamp and duration is dummy value

            var startFrame = Time.frameCount;
            await sut.WaitForNextActionAsync(nextAction);
            var endFrame = Time.frameCount;

            Assert.That(endFrame - startFrame, Is.EqualTo(2)); // 10-3-5
        }

        [Test]
        public async Task WaitForNextActionAsync_TimeDelayMode_ZeroTimeDifference_NoDelay()
        {
            var sut = new Delayer(DelayMode.DelayByTimestamp, true, new MockReplayStateController())
                { _lastTimestamp = 4.5f };
            var nextAction = CreateFakeAction(timestamp: 4.5f);

            var startTime = Time.unscaledTime;
            await sut.WaitForNextActionAsync(nextAction);
            var endTime = Time.unscaledTime;

            Assert.That(endTime - startTime, Is.EqualTo(0f));
        }

        [Test]
        public async Task WaitForNextActionAsync_TimeDelayMode_NegativeTimeDifference_NoDelay()
        {
            var sut = new Delayer(DelayMode.DelayByTimestamp, true, new MockReplayStateController())
                { _lastTimestamp = 6.7f };
            var nextAction = CreateFakeAction(frameCount: 9999, timestamp: 4.5f); // frameCount is dummy value

            var startTime = Time.unscaledTime;
            await sut.WaitForNextActionAsync(nextAction);
            var endTime = Time.unscaledTime;

            Assert.That(endTime - startTime, Is.EqualTo(0f));
        }

        [Test]
        [Category("IgnoreCI")]
        [TimeScale(4.0f)]
        public async Task WaitForNextActionAsync_TimeDelayMode_PositiveTimeDifference_DelaysCorrectly()
        {
            var sut = new Delayer(DelayMode.DelayByTimestamp, true, new MockReplayStateController())
                { _lastTimestamp = 4.5f };
            var nextAction = CreateFakeAction(frameCount: 9999, timestamp: 6.7f); // frameCount is dummy value

            var startTime = Time.time;
            await sut.WaitForNextActionAsync(nextAction);
            var endTime = Time.time;

            Assert.That(endTime - startTime, Is.GreaterThan(2.2f).And.LessThan(3.0f));
        }

        [Test]
        [Category("IgnoreCI")]
        [TimeScale(4.0f)]
        public async Task WaitForNextActionAsync_TimeDelayMode_MultiFrameAction_DelaysCorrectly()
        {
            var sut = new Delayer(DelayMode.DelayByTimestamp, true, new MockReplayStateController())
                { _lastTimestamp = 4.5f };
            var nextAction = CreateFakeMultiFrameAction(frameCount: 9999, timestamp: 10.0f,
                durationFrames: 999, duration: 3.0f); // frameCount and durationFrames is dummy value

            var startTime = Time.time;
            await sut.WaitForNextActionAsync(nextAction);
            var endTime = Time.time;

            Assert.That(endTime - startTime, Is.GreaterThan(2.5f).And.LessThan(3.0f)); // 10.0 - 4.5 - 3.0
        }

        [Test]
        public async Task WaitForNextActionAsync_NextActionIsNoDelay_NoDelay(
            [Values(DelayMode.DelayByFrameCount, DelayMode.DelayByTimestamp)]
            DelayMode delayMode)
        {
            var sut = new Delayer(delayMode, true, new MockReplayStateController());
            var nextAction = CreateFakeAction(3, 4.5f, DelayType.NoDelay);

            var startFrame = Time.frameCount;
            await sut.WaitForNextActionAsync(nextAction);
            var endFrame = Time.frameCount;

            Assert.That(endFrame - startFrame, Is.EqualTo(0).Or.EqualTo(1));
        }

        [Test]
        public async Task WaitForNextActionAsync_UpdateLastFrameCount([Values] DelayType delayType)
        {
            var sut = new Delayer(DelayMode.NoDelay, true, new MockReplayStateController());
            var nextAction = CreateFakeAction(3, 4.5f, delayType);
            await sut.WaitForNextActionAsync(nextAction);

            Assert.That(sut._lastFrameCount, Is.EqualTo(3));
        }

        [Test]
        public async Task WaitForNextActionAsync_UpdateLastTimestamp([Values] DelayType delayType)
        {
            var sut = new Delayer(DelayMode.NoDelay, true, new MockReplayStateController());
            var nextAction = CreateFakeAction(3, 4.5f, delayType);
            await sut.WaitForNextActionAsync(nextAction);

            Assert.That(sut._lastTimestamp, Is.EqualTo(4.5f));
        }

        [Test]
        public async Task WaitForNextActionAsync_MultiFrameAction_UpdateLastFrameCountNotSubtractedDuration(
            [Values] DelayType delayType)
        {
            var sut = new Delayer(DelayMode.NoDelay, true, new MockReplayStateController());
            var nextAction = CreateFakeMultiFrameAction(13, 14.5f, 5.6f, 7, delayType);
            await sut.WaitForNextActionAsync(nextAction);

            Assert.That(sut._lastFrameCount, Is.EqualTo(13));
        }

        [Test]
        public async Task WaitForNextActionAsync_MultiFrameAction_UpdateLastTimestampNotSubtractedDuration(
            [Values] DelayType delayType)
        {
            var sut = new Delayer(DelayMode.NoDelay, true, new MockReplayStateController());
            var nextAction = CreateFakeMultiFrameAction(13, 14.5f, 5.6f, 7, delayType);
            await sut.WaitForNextActionAsync(nextAction);

            Assert.That(sut._lastTimestamp, Is.EqualTo(14.5f));
        }

        [Test]
        public async Task WaitForNextActionAsync_FrameDelayMode_WhenCancelled_ThrowsOperationCanceledException()
        {
            var sut = new Delayer(DelayMode.DelayByFrameCount, true, new MockReplayStateController())
                { _lastFrameCount = 3 };
            var nextAction = CreateFakeAction(frameCount: 100);

            using var cts = new CancellationTokenSource();
            var task = sut.WaitForNextActionAsync(nextAction, cts.Token);

            try
            {
                cts.Cancel();
                await task;
                Assert.Fail("Expected OperationCanceledException to be thrown");
            }
            catch (OperationCanceledException)
            {
                // pass
            }
        }

        [Test]
        public async Task WaitForNextActionAsync_TimeDelayMode_WhenCancelled_ThrowsOperationCanceledException()
        {
            var sut = new Delayer(DelayMode.DelayByTimestamp, true, new MockReplayStateController())
                { _lastTimestamp = 1.0f };
            var nextAction = CreateFakeAction(timestamp: 100.0f);

            using var cts = new CancellationTokenSource();
            var task = sut.WaitForNextActionAsync(nextAction, cts.Token);

            try
            {
                cts.Cancel();
                await task;
                Assert.Fail("Expected OperationCanceledException to be thrown");
            }
            catch (OperationCanceledException)
            {
                // pass
            }
        }

        [Test]
        [SuppressMessage("ReSharper", "AccessToModifiedClosure")]
        public async Task WaitForNextActionAsync_WhenStateIsPaused_WaitsUntilResumed(
            [Values] DelayMode delayMode,
            [Values] DelayType delayType)
        {
            var mockReplayStateController = new MockReplayStateController { State = ReplayState.Paused };
            var sut = new Delayer(delayMode, true, mockReplayStateController);
            var action = CreateFakeAction(frameCount: 1, timestamp: 0.1f, delayType: delayType);
            var completed = false;
            var task = sut.WaitForNextActionAsync(action).ContinueWith(() => completed = true);
            // Nothing is expected to happen here, so there is no condition to wait for; the window only
            // gives the code under test its chance to act before the absence is asserted.
#pragma warning disable UTF4004
            await Task.Delay(100);
#pragma warning restore UTF4004

            Assert.That(completed, Is.False);

            mockReplayStateController.State = ReplayState.Replaying;
            await task;

            Assert.That(completed, Is.True);
        }

        [Test]
        public async Task WaitForNextActionAsync_WhenStateIsStepping_CallsOnStepCompleted(
            [Values] DelayMode delayMode,
            [Values] DelayType delayType)
        {
            var wasPauseCalled = false;
            var mockReplayStateController = new MockReplayStateController
            {
                State = ReplayState.Stepping,
                PauseDelegate = () => wasPauseCalled = true
            };

            var sut = new Delayer(delayMode, true, mockReplayStateController);
            var action = CreateFakeAction(frameCount: 1, timestamp: 0.1f, delayType: delayType);

            await sut.WaitForNextActionAsync(action);

            Assert.That(wasPauseCalled, Is.True);
        }

        [Test]
        [Timeout(10000)]
        public async Task WaitForNextActionAsync_FrameDelayMode_WhenStateIsStepping_SkipsDelay()
        {
            var mockReplayStateController = new MockReplayStateController
            {
                State = ReplayState.Stepping,
                PauseDelegate = () => { }
            };
            var sut = new Delayer(DelayMode.DelayByFrameCount, true, mockReplayStateController)
                { _lastFrameCount = 0 };
            var nextAction = CreateFakeAction(frameCount: 1000);

            var startFrame = Time.frameCount;
            await sut.WaitForNextActionAsync(nextAction);
            var endFrame = Time.frameCount;

            Assert.That(endFrame - startFrame, Is.EqualTo(0).Or.EqualTo(1));
        }

        [Test]
        [Timeout(10000)]
        public async Task WaitForNextActionAsync_TimeDelayMode_WhenStateIsStepping_SkipsDelay()
        {
            var mockReplayStateController = new MockReplayStateController
            {
                State = ReplayState.Stepping,
                PauseDelegate = () => { }
            };
            var sut = new Delayer(DelayMode.DelayByTimestamp, true, mockReplayStateController)
                { _lastTimestamp = 0f };
            var nextAction = CreateFakeAction(timestamp: 1000f);

            var startTime = Time.unscaledTime;
            await sut.WaitForNextActionAsync(nextAction);
            var endTime = Time.unscaledTime;

            Assert.That(endTime - startTime, Is.LessThan(1.0f));
        }

        [Test]
        [Timeout(10000)]
        public async Task WaitForNextActionAsync_FrameDelayMode_WhenSteppedDuringDelay_SkipsRemainingDelay()
        {
            var mockReplayStateController = new MockReplayStateController
            {
                State = ReplayState.Paused,
                PauseDelegate = () => { }
            };
            var sut = new Delayer(DelayMode.DelayByFrameCount, true, mockReplayStateController)
                { _lastFrameCount = 0 };
            var nextAction = CreateFakeAction(frameCount: 1000);

            var startFrame = Time.frameCount;
            var task = sut.WaitForNextActionAsync(nextAction);
            await UniTask.NextFrame(); // let delay loop reach the inner pause loop

            mockReplayStateController.State = ReplayState.Stepping;
            await task;
            var endFrame = Time.frameCount;

            Assert.That(endFrame - startFrame, Is.LessThan(10));
        }

        [Test]
        [Timeout(10000)]
        public async Task WaitForNextActionAsync_TimeDelayMode_WhenSteppedDuringDelay_SkipsRemainingDelay()
        {
            var mockReplayStateController = new MockReplayStateController
            {
                State = ReplayState.Paused,
                PauseDelegate = () => { }
            };
            var sut = new Delayer(DelayMode.DelayByTimestamp, true, mockReplayStateController)
                { _lastTimestamp = 0f };
            var nextAction = CreateFakeAction(timestamp: 1000f);

            var startTime = Time.unscaledTime;
            var task = sut.WaitForNextActionAsync(nextAction);
            await UniTask.NextFrame(); // let delay loop reach the inner pause loop

            mockReplayStateController.State = ReplayState.Stepping;
            await task;
            var endTime = Time.unscaledTime;

            Assert.That(endTime - startTime, Is.LessThan(1.0f));
        }

        [Test]
        [TimeScale(0f)]
        public async Task
            WaitForNextActionAsync_DelayByTimestampAndUseTimeScaleIsTrueAndTimeScaleIsZero_DoesNotComplete()
        {
            var sut = new Delayer(DelayMode.DelayByTimestamp, true, new MockReplayStateController())
                { _lastTimestamp = 4.5f };
            var nextAction = CreateFakeAction(timestamp: 6.7f);

            using var cts = new CancellationTokenSource();
            var completed = false;
            sut.WaitForNextActionAsync(nextAction, cts.Token).ContinueWith(() => completed = true)
                .SuppressCancellationThrow().Forget();
            // Nothing is expected to happen here, so there is no condition to wait for; the window, longer than
            // the time difference, only gives the code under test its chance to complete before the absence is asserted.
#pragma warning disable UTF4004
            await UniTask.Delay(TimeSpan.FromSeconds(2.5D), ignoreTimeScale: true, cancellationToken: cts.Token);
#pragma warning restore UTF4004
            cts.Cancel();

            Assert.That(completed, Is.False);
        }

        [Test]
        [TimeScale(2.0f)]
        public async Task
            WaitForNextActionAsync_DelayByTimestampAndUseTimeScaleIsFalse_WaitsTimeDifferenceInUnscaledTime()
        {
            var sut = new Delayer(DelayMode.DelayByTimestamp, false, new MockReplayStateController())
                { _lastTimestamp = 4.5f };
            var nextAction = CreateFakeAction(timestamp: 6.7f);

            var startTime = Time.unscaledTime;
            await sut.WaitForNextActionAsync(nextAction);
            var endTime = Time.unscaledTime;

            Assert.That(endTime - startTime, Is.GreaterThan(2.2f).And.LessThan(3.0f));
        }

        [Test]
        public async Task WaitForNextActionAsync_NoDelayMode_InputsOtherThanDelayModeDoNotAffectDelay(
            [Values] bool useTimeScale,
            [Values(0f, 2f)] float timeScale)
        {
            Time.timeScale = timeScale;
            var sut = new Delayer(DelayMode.NoDelay, useTimeScale, new MockReplayStateController());
            var nextAction = CreateFakeAction();

            var startFrame = Time.frameCount;
            await sut.WaitForNextActionAsync(nextAction);
            var endFrame = Time.frameCount;

            Assert.That(endFrame - startFrame, Is.EqualTo(0).Or.EqualTo(1));
        }

        [Test]
        public async Task
            WaitForNextActionAsync_FrameDelayMode_PositiveFrameDifference_InputsOtherThanFrameDifferenceDoNotAffectFrameDelay(
                [Values] bool useTimeScale,
                [Values(0f, 2f)] float timeScale)
        {
            Time.timeScale = timeScale;
            var sut = new Delayer(DelayMode.DelayByFrameCount, useTimeScale, new MockReplayStateController())
                { _lastFrameCount = 3 };
            var nextAction = CreateFakeAction(frameCount: 7);

            var startFrame = Time.frameCount;
            await sut.WaitForNextActionAsync(nextAction);
            var endFrame = Time.frameCount;

            Assert.That(endFrame - startFrame, Is.EqualTo(4));
        }

        [Test]
        [Timeout(10000)]
        public async Task
            WaitForNextActionAsync_DelayByTimestampAndUseTimeScaleIsFalse_InputsOtherThanTimeDifferenceDoNotAffectWaitTime(
                [Values(0f, 2f)] float timeScale)
        {
            Time.timeScale = timeScale;
            var sut = new Delayer(DelayMode.DelayByTimestamp, false, new MockReplayStateController())
                { _lastTimestamp = 4.5f };
            var nextAction = CreateFakeAction(timestamp: 6.7f);

            var startTime = Time.unscaledTime;
            await sut.WaitForNextActionAsync(nextAction);
            var endTime = Time.unscaledTime;

            Assert.That(endTime - startTime, Is.GreaterThan(2.2f).And.LessThan(3.0f));
        }
    }
}
