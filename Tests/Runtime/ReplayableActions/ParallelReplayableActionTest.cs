// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.TestDoubles;
using UnityEngine;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class ParallelReplayableActionTest
    {
        private static ParallelReplayableAction CreateStartAction() =>
            new StubParallelActionThatThrowsException
            {
                FrameCount = Time.frameCount,
                UnscaledTime = Time.unscaledTime,
                ActionPhase = ParallelActionPhase.Start
            };

        [Test]
        public void Constructor_TwoActions_AssignsDifferentActionIds()
        {
            var first = CreateStartAction();

            var second = CreateStartAction();

            Assert.That(second.ActionId, Is.Not.EqualTo(first.ActionId));
        }

        [Test]
        public async Task CreateEndAction_AfterFramesAdvanced_ReturnsEndActionOfSameActionIdAtCurrentFrame()
        {
            var sut = CreateStartAction();
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();

            var actual = sut.CreateEndAction();

            Assert.That(actual, Is.TypeOf<StubParallelActionThatThrowsException>(), "Type");
            Assert.That(actual.ActionId, Is.EqualTo(sut.ActionId), "ActionId");
            Assert.That(actual.ActionPhase, Is.EqualTo(ParallelActionPhase.End), "ActionPhase");
            Assert.That(actual.FrameCount, Is.EqualTo(Time.frameCount), "FrameCount");
            Assert.That(actual.UnscaledTime, Is.EqualTo(Time.unscaledTime), "UnscaledTime");
            Assert.That(actual.Duration, Is.EqualTo(Time.unscaledTime - sut.UnscaledTime), "Duration");
        }

        [Test]
        public async Task CreateEndAction_AfterFramesAdvanced_DoesNotModifyStartAction()
        {
            var sut = CreateStartAction();
            var expectedFrameCount = sut.FrameCount;
            var expectedUnscaledTime = sut.UnscaledTime;
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();

            sut.CreateEndAction();

            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.Start), "ActionPhase");
            Assert.That(sut.FrameCount, Is.EqualTo(expectedFrameCount), "FrameCount");
            Assert.That(sut.UnscaledTime, Is.EqualTo(expectedUnscaledTime), "UnscaledTime");
            Assert.That(sut.Duration, Is.EqualTo(0f), "Duration");
        }

        [Test]
        [Category("Acceptance")]
        public async Task CreateCancelAction_AfterFramesAdvanced_ReturnsCancelActionOfSameActionIdAtCurrentFrame()
        {
            var sut = CreateStartAction();
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();

            var actual = sut.CreateCancelAction();

            Assert.That(actual, Is.TypeOf<StubParallelActionThatThrowsException>(), "Type");
            Assert.That(actual.ActionId, Is.EqualTo(sut.ActionId), "ActionId");
            Assert.That(actual.ActionPhase, Is.EqualTo(ParallelActionPhase.Cancel), "ActionPhase");
            Assert.That(actual.FrameCount, Is.EqualTo(Time.frameCount), "FrameCount");
            Assert.That(actual.UnscaledTime, Is.EqualTo(Time.unscaledTime), "UnscaledTime");
        }

        [Test]
        [Category("Acceptance")]
        public async Task CreateCancelAction_AfterFramesAdvanced_DoesNotModifyStartAction()
        {
            var sut = CreateStartAction();
            var expectedFrameCount = sut.FrameCount;
            var expectedUnscaledTime = sut.UnscaledTime;
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();

            sut.CreateCancelAction();

            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.Start), "ActionPhase");
            Assert.That(sut.FrameCount, Is.EqualTo(expectedFrameCount), "FrameCount");
            Assert.That(sut.UnscaledTime, Is.EqualTo(expectedUnscaledTime), "UnscaledTime");
        }
    }
}
