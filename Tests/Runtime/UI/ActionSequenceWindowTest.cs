// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.Internals;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.Operators;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    public class ActionSequenceWindowTest
    {
        private readonly IReplayStateController _controller = new MockReplayStateController();
        private readonly ReplayConfig _config = new() { ReplayableTypes = { typeof(DummyAction) } };

        private const string ActionSequenceWindowName = "ActionSequenceWindow(Clone)";
        private const string ActionDetailWindowName = "ActionDetailWindow(Clone)";
        // private const int QueueSize = 6;

        private static Queue<IReplayableAction> CreateQueue(int count)
        {
            var queue = new Queue<IReplayableAction>();
            for (var i = 1; i <= count; i++)
            {
                queue.Enqueue(new DummyAction { IconText = i.ToString("00") });
            }

            return queue;
        }

        private static ActionIcon[] GetActionIcons()
        {
            var window = GameObject.Find(ActionSequenceWindowName);
            Assert.That(window, Is.Not.Null);

            return window.GetComponentsInChildren<ActionIcon>()
                .Where(x => x.gameObject.name != ActionSequenceWindowName).ToArray();
        }

        [Test]
        [CreateScene]
        public async Task Constructor_WithEmptyQueue_CreatesWindowWithNoIcons()
        {
            var queue = CreateQueue(0);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await Task.Yield();

            var actionIcons = GetActionIcons();
            Assert.That(actionIcons, Is.Empty);
        }

        [Test]
        [CreateScene]
        public async Task NextAction_FirstCall_CreatesAllIcons()
        {
            var queue = CreateQueue(3);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync(); // first call to create icons

            var actionIcons = GetActionIcons();
            Assert.That(actionIcons.Count(), Is.EqualTo(3), "Display all icons for initial queue.");
            Assert.That(queue, Has.Count.EqualTo(3), "Replay queue is not modified.");
        }

        [Test]
        [CreateScene]
        public async Task NextAction_ExistsActionInQueue_AddIconAndScroll()
        {
            var queue = CreateQueue(6);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync(); // first call to create icons

            queue.Dequeue();
            queue.Enqueue(new DummyAction { IconText = "Enqueued" });
            await sut.NextActionAsync();

            var actionIcons = GetActionIcons();
            Assert.That(actionIcons.Count(), Is.EqualTo(7));

            await ScreenshotHelper.TakeScreenshotAsync();
        }

        [Test]
        [CreateScene]
        public async Task NextAction_NotExistsActionInQueue_Scroll()
        {
            var queue = CreateQueue(6);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync(); // first call to create icons

            queue.Dequeue(); // without enqueue
            await sut.NextActionAsync();

            var actionIcons = GetActionIcons();
            Assert.That(actionIcons.Count(), Is.EqualTo(6));

            await ScreenshotHelper.TakeScreenshotAsync();
        }

        [Test]
        [CreateScene]
        public async Task NextAction_ScrollOut_ReturnsOverflowIcon()
        {
            var queue = CreateQueue(6);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync(); // first call to create icons

            for (var i = 0; i < 10; i++)
            {
                queue.Dequeue();
                queue.Enqueue(new DummyAction { IconText = $"E{i}" });
                await sut.NextActionAsync();
                await ScreenshotHelper.TakeScreenshotAsync();
            }

            var actionIcons = GetActionIcons();
            Assert.That(actionIcons.Count(), Is.EqualTo(11)); // display max
        }

        [Test]
        [CreateScene]
        public async Task OnIconClicked_Replaying_Pause()
        {
            var wasPauseCalled = false;
            var mockReplayStateController = new MockReplayStateController
            {
                State = ReplayState.Replaying,
                PauseDelegate = () => wasPauseCalled = true
            };

            var queue = CreateQueue(3);
            using var sut = new ActionSequenceWindow(queue, _config, mockReplayStateController);
            await sut.NextActionAsync(); // first call to create icons

            // click background
            var finder = new GameObjectFinder(0.1d);
            var result = await finder.FindByNameAsync(ActionSequenceWindowName, reachable: false);
            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(result.GameObject);

            Assert.That(wasPauseCalled, Is.True);

            await finder.FindByNameAsync("PauseMenu", reachable: false); // display PauseMenu
        }

        [TestCase(ReplayState.Paused)]
        [TestCase(ReplayState.Stepping)]
        [CreateScene]
        public async Task OnIconClicked_NotReplaying_DoesNotCallPause(ReplayState state)
        {
            var wasPauseCalled = false;
            var mockReplayStateController = new MockReplayStateController
            {
                State = state,
                PauseDelegate = () => wasPauseCalled = true
            };

            var queue = CreateQueue(3);
            using var sut = new ActionSequenceWindow(queue, _config, mockReplayStateController);
            await sut.NextActionAsync(); // first call to create icons

            // click background
            var finder = new GameObjectFinder(0.1d);
            var result = await finder.FindByNameAsync(ActionSequenceWindowName, reachable: false);
            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(result.GameObject);

            Assert.That(wasPauseCalled, Is.False);
        }

        [TestCase(ReplayState.Replaying)]
        [TestCase(ReplayState.Paused)]
        [TestCase(ReplayState.Stepping)]
        [CreateScene]
        [SuppressMessage("ReSharper", "ObjectCreationAsStatement")]
        public async Task OnIconClicked_Icon_ShowActionDetail(ReplayState state)
        {
            var mockReplayStateController = new MockReplayStateController
            {
                State = state,
                PauseDelegate = () => { }
            };

            var queue = CreateQueue(3);
            using var sut = new ActionSequenceWindow(queue, _config, mockReplayStateController);
            await sut.NextActionAsync(); // first call to create icons

            var actionIcons = GetActionIcons().ToArray();
            if (actionIcons[1].TryGetComponent<ActionIcon>(out var clickHandler))
            {
                clickHandler.OnPointerClick(new PointerEventData(EventSystem.current));
            }

            new GameObject("EventSystem", typeof(EventSystem));
            await Awaitable.NextFrameAsync();

            var finder = new GameObjectFinder(0.1d);
            var result = await finder.FindByNameAsync(ActionDetailWindowName);
            var title = result.GameObject.GetComponentsInChildren<Text>().First(x => x.name == "Title");
            Assert.That(title.text, Is.EqualTo("DummyAction (02)"));
        }
    }
}
