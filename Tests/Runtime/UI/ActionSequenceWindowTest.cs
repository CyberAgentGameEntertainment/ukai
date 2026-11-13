// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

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

        private delegate Task SkipAction(ActionSequenceWindow sut, MockReplayStateController controller,
            ReplayableAction action);

        private static async Task SkipBySkipButton(ActionSequenceWindow sut, MockReplayStateController controller,
            ReplayableAction action)
        {
            controller.State = ReplayState.PausedOnError;
            controller.SkipDelegate = () => { };
            sut.OnError(new Exception(), action);

            var skipButton = await s_finder.FindByNameAsync("SkipButton", interactable: true);
            await new UguiClickOperator().OperateAsync(skipButton.GameObject);
        }

        private static Task SkipByAutoSkip(ActionSequenceWindow sut, MockReplayStateController controller,
            ReplayableAction action)
        {
            sut.OnAutoSkipped(action);
            return Task.CompletedTask;
        }

        public enum SkippedBy
        {
            SkipButton,
            AutoSkip
        }

        private static readonly Dictionary<SkippedBy, SkipAction> s_skipActions = new()
        {
            { SkippedBy.SkipButton, SkipBySkipButton },
            { SkippedBy.AutoSkip, SkipByAutoSkip }
        };

        private static async Task<ActionIcon> GetActionIcon(ReplayableAction action)
        {
            var actionIcons = await GetActionIcons();
            return actionIcons.Single(x => x.Action == action);
        }

        private static bool IsPictShown(ActionIcon actionIcon, string pictName)
        {
            return actionIcon.transform.Find(pictName).gameObject.activeInHierarchy;
        }

        [TestCase(SkippedBy.SkipButton)]
        [TestCase(SkippedBy.AutoSkip)]
        [CreateScene]
        [FocusGameView]
        [Category("Integration")]
        [Category("Acceptance")]
        public async Task ActionSkipped_SkippedPictIsShownOnItsIcon(SkippedBy skippedBy)
        {
            var controller = new MockReplayStateController();
            var queue = CreateQueue(3);
            var action = queue.Peek();
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons

            await s_skipActions[skippedBy](sut, controller, action);

            var actual = await GetActionIcon(action);
            Assert.That(IsPictShown(actual, "SkippedPict"), Is.True, "SkippedPict");
            Assert.That(actual.OnSkipped, Is.True, "OnSkipped");
        }

        [TestCase(SkippedBy.SkipButton)]
        [TestCase(SkippedBy.AutoSkip)]
        [CreateScene]
        [FocusGameView]
        [Category("Integration")]
        [Category("Acceptance")]
        public async Task ActionSkipped_OnErrorPictIsHidden(SkippedBy skippedBy)
        {
            var controller = new MockReplayStateController();
            var queue = CreateQueue(3);
            var action = queue.Peek();
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons

            await s_skipActions[skippedBy](sut, controller, action);

            var actual = await GetActionIcon(action);
            Assert.That(IsPictShown(actual, "OnErrorPict"), Is.False);
        }

        // Parallel actions are not tested with SkipButton: their errors move the replay to Paused, not PausedOnError,
        // where SkipButton is hidden, so a parallel action is never skipped manually.
        [Test]
        [CreateScene]
        [FocusGameView]
        [Category("Integration")]
        [Category("Acceptance")]
        public async Task ParallelActionSkippedOnStart_SkippedPictIsShownOnStartIcon()
        {
            var controller = new MockReplayStateController();
            var startAction = new DragAction(new GameObject(), Vector2.zero);
            var endAction = startAction.CreateEndAction(Vector2.zero);
            var queue = new Queue<ReplayableAction>(new ReplayableAction[] { startAction, endAction });
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons

            await SkipByAutoSkip(sut, controller, startAction);

            var startIcon = await GetActionIcon(startAction);
            var endIcon = await GetActionIcon(endAction);
            Assert.That(IsPictShown(startIcon, "SkippedPict"), Is.True, "SkippedPict on Start icon");
            Assert.That(IsPictShown(endIcon, "SkippedPict"), Is.False, "SkippedPict on End icon");
        }

        // Not tested with SkipButton for the same reason as ParallelActionSkippedOnStart_SkippedPictIsShownOnStartIcon.
        [Test]
        [CreateScene]
        [FocusGameView]
        [Category("Integration")]
        [Category("Acceptance")]
        public async Task ParallelActionSkippedAwaitingEnd_SkippedPictIsShownOnEndIcon()
        {
            var controller = new MockReplayStateController();
            var startAction = new StubParallelActionThatThrowsException();
            var endAction = startAction.CreateEndAction();
            var queue = new Queue<ReplayableAction>(new ReplayableAction[] { startAction, endAction });
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons

            await SkipByAutoSkip(sut, controller, endAction);

            var startIcon = await GetActionIcon(startAction);
            var endIcon = await GetActionIcon(endAction);
            Assert.That(IsPictShown(endIcon, "SkippedPict"), Is.True, "SkippedPict on End icon");
            Assert.That(IsPictShown(startIcon, "SkippedPict"), Is.False, "SkippedPict on Start icon");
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
        [FocusGameView]
        [Category("Integration")]
        public async Task ActionNotSkipped_SkippedPictIsHidden(ActionState actionState)
        {
            var controller = new MockReplayStateController();
            var queue = CreateQueue(3);
            var action = queue.Peek();
            using var sut = new ActionSequenceWindow(queue, _config, controller);
            await sut.NextActionAsync(); // first call to create icons

            await s_arrangeActionStates[actionState](sut, controller, queue);

            var actual = await GetActionIcon(action);
            Assert.That(IsPictShown(actual, "SkippedPict"), Is.False);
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
        public async Task SkippedIconReusedFromPool_SkippedPictIsHidden()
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
            Assert.That(IsPictShown(skippedIcon, "SkippedPict"), Is.False);
        }

        [Test]
        [CreateScene(camera: true)]
        [Category("Integration")]
        [Category("VisualVerification")]
        [Description("After running this test, verify the screenshots from the following perspectives: "
                     + "Visual state representation: the icon of the skipped action is distinguishable from the icons not skipped and from the icon showing an error. "
                     + "Rendering quality: the SkippedPict is not distorted or clipped, and the original action icon remains recognizable.")]
        public async Task ActionSkipped_IconShowsSkippedRepresentation()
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
