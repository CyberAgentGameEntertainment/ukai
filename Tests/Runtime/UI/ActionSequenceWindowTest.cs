// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/Design/Replay_ja.md

#nullable enable

using System;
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
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    public class ActionSequenceWindowTest
    {
        private static readonly GameObjectFinder s_finder = new(0.1d);
        private readonly IReplayStateController _controller = new MockReplayStateController();

        private readonly Config _config = new()
        {
            ReplayableTypes = { typeof(DummyAction), typeof(StubParallelActionThatThrowsException) }
        };

        private const string ActionSequenceWindowName = "ActionSequenceWindow(Clone)";
        private const string ActionDetailWindowName = "ActionDetailWindow(Clone)";

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance(); // the EventSystem created with the canvas is unloaded with the previous test's scene
        }

        private static Queue<ReplayableAction> CreateQueue(int count)
        {
            var queue = new Queue<ReplayableAction>();
            for (var i = 1; i <= count; i++)
            {
                queue.Enqueue(new DummyAction(iconText: i.ToString("00")));
            }

            return queue;
        }

        private static async Task<ActionIcon[]> GetActionIcons()
        {
            var result = await s_finder.FindByNameAsync(ActionSequenceWindowName, reachable: false);
            return result.GameObject.GetComponentsInChildren<ActionIcon>()
                .Where(x => x.gameObject.name != ActionSequenceWindowName).ToArray();
        }

        [Test]
        [CreateScene]
        public async Task Constructor_WithEmptyQueue_CreatesWindowWithNoIcons()
        {
            var queue = CreateQueue(0);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await Task.Yield();

            var actionIcons = await GetActionIcons();
            Assert.That(actionIcons, Is.Empty);
        }

        [Test]
        [CreateScene]
        public async Task NextAction_FirstCall_CreatesAllIcons()
        {
            var queue = CreateQueue(3);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync(); // first call to create icons

            var actionIcons = await GetActionIcons();
            Assert.That(actionIcons.Count(), Is.EqualTo(3), "Display all icons for initial queue.");
            Assert.That(queue, Has.Count.EqualTo(3), "Replay queue is not modified.");
        }

        [Test]
        [CreateScene]
        [TimeScale(10.0f)]
        public async Task NextAction_ExistsActionInQueue_AddIconAndScroll()
        {
            var queue = CreateQueue(6);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync(); // first call to create icons

            queue.Dequeue();
            queue.Enqueue(new DummyAction(iconText: "Enqueued"));
            await sut.NextActionAsync();

            var actionIcons = await GetActionIcons();
            Assert.That(actionIcons.Count(), Is.EqualTo(7));
        }

        [Test]
        [CreateScene]
        [TimeScale(10.0f)]
        public async Task NextAction_NotExistsActionInQueue_Scroll()
        {
            var queue = CreateQueue(6);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync(); // first call to create icons

            queue.Dequeue(); // without enqueue
            await sut.NextActionAsync();

            var actionIcons = await GetActionIcons();
            Assert.That(actionIcons.Count(), Is.EqualTo(6));
        }

        [Test]
        [CreateScene]
        [TimeScale(10.0f)]
        public async Task NextAction_ScrollOut_ReturnsOverflowIcon()
        {
            var queue = CreateQueue(6);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync(); // first call to create icons

            for (var i = 0; i < 10; i++)
            {
                queue.Dequeue();
                queue.Enqueue(new DummyAction(iconText: $"E{i}"));
                await sut.NextActionAsync();
            }

            var actionIcons = await GetActionIcons();
            Assert.That(actionIcons.Count(), Is.EqualTo(11)); // display max
        }

        private static readonly string[] s_iconNamesInReplayOrder =
        {
            "ActionIcon__DummyAction__01", "ActionIcon__DummyAction__02", "ActionIcon__DummyAction__03",
            "ActionIcon__DummyAction__04", "ActionIcon__DummyAction__05", "ActionIcon__DummyAction__06",
            "ActionIcon__DummyAction__07", "ActionIcon__DummyAction__08",
        };

        private static async Task<string[]> GetIconNamesFromTopAsync()
        {
            var icons = await GetActionIcons();
            return icons.OrderByDescending(x => x.GetComponent<RectTransform>().anchoredPosition.y)
                .Select(x => x.name).ToArray();
        }

        private static async Task<ActionIcon> GetCenterIconAsync()
        {
            var icons = await GetActionIcons();
            return icons.Single(x => Mathf.Abs(x.GetComponent<RectTransform>().anchoredPosition.y) < 1f);
        }

        [Test]
        [CreateScene]
        [TimeScale(10.0f)]
        public async Task NextActionCalledAfterScrollCompleted_IconsAreArrangedByReplayOrder()
        {
            var queue = CreateQueue(8); // more than ReadForwardQueueSize to add icons while scrolling
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync();
            queue.Dequeue();
            await sut.NextActionAsync();
            queue.Dequeue();

            await sut.NextActionAsync();

            var centerIcon = await GetCenterIconAsync();
            Assert.That(centerIcon.name, Is.EqualTo("ActionIcon__DummyAction__03"), "center");
            Assert.That(await GetIconNamesFromTopAsync(), Is.EqualTo(s_iconNamesInReplayOrder), "order");
        }

        [Test]
        [CreateScene]
        [TimeScale(10.0f)]
        public async Task NextActionCalledWhileScrolling_IconsAreArrangedByReplayOrder()
        {
            var queue = CreateQueue(8); // more than ReadForwardQueueSize to add icons while scrolling
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync();
            queue.Dequeue();
            _ = sut.NextActionAsync();
            queue.Dequeue();

            await sut.NextActionAsync();

            var centerIcon = await GetCenterIconAsync();
            Assert.That(centerIcon.name, Is.EqualTo("ActionIcon__DummyAction__03"), "center");
            Assert.That(await GetIconNamesFromTopAsync(), Is.EqualTo(s_iconNamesInReplayOrder), "order");
        }

        [Test]
        [CreateScene]
        public async Task NextActionCalledWhileScrolling_UnfinishedScrollIsSkipped()
        {
            var queue = CreateQueue(3);
            using var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync();
            queue.Dequeue();
            _ = sut.NextActionAsync();
            queue.Dequeue();

            _ = sut.NextActionAsync();

            // Observed in the same frame: waiting for a finder would let a queued scroll catch up
            var icon = GameObject.Find("ActionIcon__DummyAction__03").GetComponent<RectTransform>();
            // Compared approximately rather than exactly: the snapped position is the sum of per-frame float
            // deltas, which can land just below -72. RangeConstraint has no Within.
            Assert.That(icon.anchoredPosition.y, Is.InRange(-72f, 0f)
                .Using<float>((x, y) => Mathf.Approximately(x, y) ? 0 : x.CompareTo(y)));
        }

        [Test]
        [CreateScene]
        public async Task DisposedWhileScrolling_WindowIsDestroyed()
        {
            var queue = CreateQueue(2);
            var sut = new ActionSequenceWindow(queue, _config, _controller);
            await sut.NextActionAsync();
            queue.Dequeue();
            var scrolling = sut.NextActionAsync();

            sut.Dispose();
            await scrolling;
            await Task.Yield(); // Object.Destroy takes effect at the end of the frame

            Assert.That(GameObject.Find(ActionSequenceWindowName), Is.Null);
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
            var result = await s_finder.FindByNameAsync(ActionSequenceWindowName, reachable: false);
            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(result.GameObject);

            Assert.That(wasPauseCalled, Is.True);

            await s_finder.FindByNameAsync("PauseMenu", reachable: false); // display PauseMenu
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
            var result = await s_finder.FindByNameAsync(ActionSequenceWindowName, reachable: false);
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

            var actionIcons = await GetActionIcons();
            await new UguiClickOperator().OperateAsync(actionIcons[1].gameObject);
            await Awaitable.NextFrameAsync();

            var result = await s_finder.FindByNameAsync(ActionDetailWindowName, reachable: false);
            var title = result.GameObject.GetComponentsInChildren<Text>().First(x => x.name == "Title");
            Assert.That(title.text, Is.EqualTo("DummyAction (02)"));
        }

        private static async Task SkipBySkipButton(ActionSequenceWindow sut, MockReplayStateController controller,
            ReplayableAction action)
        {
            controller.State = ReplayState.PausedOnError;
            controller.SkipDelegate = () => { };
            sut.OnError(new Exception(), action);

            var skipButton = await s_finder.FindByNameAsync("SkipButton", interactable: true);
            await new UguiClickOperator().OperateAsync(skipButton.GameObject);
        }

        private static Task SkipByAutoSkip(ActionSequenceWindow sut,
            ReplayableAction action)
        {
            sut.OnAutoSkipped(action);
            return Task.CompletedTask;
        }

        private static async Task<ActionIcon> GetActionIcon(ReplayableAction action)
        {
            var actionIcons = await GetActionIcons();
            return actionIcons.Single(x => x.Action == action);
        }

        private static bool IsOnErrorPictShown(ActionIcon actionIcon)
        {
            return actionIcon.transform.Find("OnErrorPict").gameObject.activeInHierarchy;
        }

        private static Color GetOnErrorPictColor(ActionIcon actionIcon)
        {
            return actionIcon.transform.Find("OnErrorPict").GetComponent<Image>().color;
        }

        [Test]
        [CreateScene]
        [Category("Integration")]
        [Category("Acceptance")]
        public async Task ActionAutoSkipped_OnErrorPictIsShownInAutoSkippedColor()
        {
            var controller = new MockReplayStateController();
            var queue = CreateQueue(3);
            var action = queue.Peek();
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons

            await SkipByAutoSkip(sut, action);

            var actual = await GetActionIcon(action);
            Assert.That(IsOnErrorPictShown(actual), Is.True, "OnErrorPict is shown");
            Assert.That(GetOnErrorPictColor(actual), Is.EqualTo(ActionIcon.AutoSkippedColor), "OnErrorPict color");
        }

        [Test]
        [CreateScene]
        [Category("Integration")]
        [Category("Acceptance")]
        public async Task ActionSkippedBySkipButton_OnErrorPictIsKeptInErrorColor()
        {
            var controller = new MockReplayStateController();
            var queue = CreateQueue(3);
            var action = queue.Peek();
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons
            var actual = await GetActionIcon(action);
            var errorColor = GetOnErrorPictColor(actual);

            await SkipBySkipButton(sut, controller, action);

            Assert.That(IsOnErrorPictShown(actual), Is.True, "OnErrorPict is shown");
            Assert.That(GetOnErrorPictColor(actual), Is.EqualTo(errorColor), "OnErrorPict color");
        }

        // Parallel actions are not tested with SkipButton: their errors move the replay to Paused, not PausedOnError,
        // where SkipButton is hidden, so a parallel action is never skipped manually.
        [Test]
        [CreateScene]
        [Category("Integration")]
        [Category("Acceptance")]
        public async Task ParallelActionAutoSkippedOnStart_OnErrorPictIsShownOnStartIcon()
        {
            var controller = new MockReplayStateController();
            var startAction = new DragAction(new GameObject(), Vector2.zero);
            var endAction = startAction.CreateEndAction(Vector2.zero);
            var queue = new Queue<ReplayableAction>(new ReplayableAction[] { startAction, endAction });
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons

            await SkipByAutoSkip(sut, startAction);

            var startIcon = await GetActionIcon(startAction);
            var endIcon = await GetActionIcon(endAction);
            Assert.That(startIcon.OnAutoSkipped, Is.True, "auto-skipped on Start icon");
            Assert.That(IsOnErrorPictShown(endIcon), Is.False, "OnErrorPict on End icon");
        }

        // Not tested with SkipButton for the same reason as ParallelActionAutoSkippedOnStart_OnErrorPictIsShownOnStartIcon.
        [Test]
        [CreateScene]
        [Category("Integration")]
        [Category("Acceptance")]
        [TimeScale(10.0f)]
        public async Task ParallelActionAutoSkippedAwaitingEnd_OnErrorPictIsShownOnEndIcon()
        {
            var controller = new MockReplayStateController();
            var startAction = new StubParallelActionThatThrowsException();
            var endAction = startAction.CreateEndAction();
            var queue = new Queue<ReplayableAction>(new ReplayableAction[] { startAction, endAction });
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons

            await SkipByAutoSkip(sut, endAction);

            var startIcon = await GetActionIcon(startAction);
            var endIcon = await GetActionIcon(endAction);
            Assert.That(endIcon.OnAutoSkipped, Is.True, "auto-skipped on End icon");
            Assert.That(IsOnErrorPictShown(startIcon), Is.False, "OnErrorPict on Start icon");
        }

        private delegate Task ArrangeActionState(ActionSequenceWindow sut, MockReplayStateController controller,
            Queue<ReplayableAction> queue);

        private static async Task ArrangeSucceeded(ActionSequenceWindow sut, MockReplayStateController controller,
            Queue<ReplayableAction> queue)
        {
            queue.Dequeue();
            await sut.NextActionAsync();
        }

        private static Task ArrangeNotYetReplayed(ActionSequenceWindow sut, MockReplayStateController controller,
            Queue<ReplayableAction> queue)
        {
            return Task.CompletedTask;
        }

        private static Task ArrangePausedOnError(ActionSequenceWindow sut, MockReplayStateController controller,
            Queue<ReplayableAction> queue)
        {
            controller.State = ReplayState.PausedOnError;
            sut.OnError(new Exception(), queue.Peek());
            return Task.CompletedTask;
        }

        private static async Task ArrangeRetried(ActionSequenceWindow sut, MockReplayStateController controller,
            Queue<ReplayableAction> queue)
        {
            controller.State = ReplayState.PausedOnError;
            controller.RetryDelegate = () => { };
            sut.OnError(new Exception(), queue.Peek());

            var retryButton = await s_finder.FindByNameAsync("RetryButton", interactable: true);
            await new UguiClickOperator().OperateAsync(retryButton.GameObject);
        }

        public enum ActionState
        {
            Succeeded,
            NotYetReplayed,
            PausedOnError,
            Retried
        }

        private static readonly Dictionary<ActionState, ArrangeActionState> s_arrangeActionStates = new()
        {
            { ActionState.Succeeded, ArrangeSucceeded },
            { ActionState.NotYetReplayed, ArrangeNotYetReplayed },
            { ActionState.PausedOnError, ArrangePausedOnError },
            { ActionState.Retried, ArrangeRetried }
        };

        [TestCase(ActionState.Succeeded)]
        [TestCase(ActionState.NotYetReplayed)]
        [TestCase(ActionState.PausedOnError)]
        [TestCase(ActionState.Retried)]
        [CreateScene]
        [Category("Integration")]
        [TimeScale(10.0f)]
        public async Task ActionNotAutoSkipped_OnErrorPictIsNotInAutoSkippedColor(ActionState actionState)
        {
            var controller = new MockReplayStateController();
            var queue = CreateQueue(3);
            var action = queue.Peek();
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons

            await s_arrangeActionStates[actionState](sut, controller, queue);

            var actual = await GetActionIcon(action);
            Assert.That(actual.OnAutoSkipped, Is.False);
        }

        private static async Task ScrollAsync(ActionSequenceWindow sut, Queue<ReplayableAction> queue, int count)
        {
            for (var i = 0; i < count; i++)
            {
                queue.Dequeue();
                queue.Enqueue(new DummyAction());
                await sut.NextActionAsync();
            }
        }

        [Test]
        [CreateScene]
        [Category("Integration")]
        [Category("Acceptance")]
        [TimeScale(10.0f)]
        public async Task AutoSkippedIconReusedFromPool_OnErrorPictIsHidden()
        {
            var controller = new MockReplayStateController();
            var queue = CreateQueue(6);
            var skippedAction = queue.Peek();
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons
            sut.OnAutoSkipped(skippedAction);
            var skippedIcon = await GetActionIcon(skippedAction);

            await ScrollAsync(sut, queue, 7); // the 6th scroll returns the skipped icon, the 7th rents it again

            Assume.That(skippedIcon.Action, Is.Not.SameAs(skippedAction), "icon is reused for another action");
            Assume.That(skippedIcon.gameObject.activeInHierarchy, Is.True, "icon is displayed");
            Assert.That(IsOnErrorPictShown(skippedIcon), Is.False);
        }

        [Test]
        [CreateScene(camera: true)]
        [Category("Integration")]
        [Category("VisualVerification")]
        [Description("After running this test, verify the screenshots from the following perspectives: "
                     + "Visual state representation: the OnErrorPict of the auto-skipped action is orange, distinguishable from the red OnErrorPict of the errored action. "
                     + "Rendering quality: the OnErrorPict is not distorted or clipped, and the original action icon remains recognizable.")]
        public async Task ActionAutoSkipped_IconShowsOnErrorPictInAutoSkippedColor()
        {
            var controller = new MockReplayStateController { State = ReplayState.PausedOnError };
            var queue = CreateQueue(6);
            var actions = queue.ToArray();
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons

            sut.OnError(new Exception(), actions[1]);
            sut.OnAutoSkipped(actions[0]);
            await Awaitable.NextFrameAsync();

            await ScreenshotHelper.TakeScreenshotAsync();
        }
    }
}
