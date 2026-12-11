// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: https://github.com/SGE-CoreTech/UkaiWorkspace/issues/45
// Test-basis: GLOSSARY.md

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.Constraints;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.Operators;
using TestHelper.UI.Paginators;
using Ukai.Internals;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using Ukai.VerifyStrategies;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Is = TestHelper.Constraints.Is;
using Object = UnityEngine.Object;

namespace Ukai.UI
{
    [TestFixture]
    public class VerifyTargetPickingModeTest
    {
        public enum PickingState
        {
            WaitingForClick,
            CandidateListShown,
        }

        public enum Exit
        {
            CancelButton,
            AddVerifyActionButton,
            CaptureStopped,
        }

        public enum ListExit
        {
            CancelButtonOfList,
            AddVerifyActionButton,
        }

        public enum ClickedPosition
        {
            OnGameButton,
            OnPositionWithAnotherCandidate,
        }

        private const string WindowName = "CapturingWindow(Clone)";
        private const string VerifyButtonName = "VerifyButton";
        private const string StopButtonName = "StopButton";
        private const string CancelButtonName = "CancelButton";
        private const string CandidateListName = "CandidateList";
        private const string ListCancelButtonName = "CandidateListCancelButton";
        private const string AddVerifyActionButtonName = "AddVerifyActionButton";
        private const string FirstCandidateName = "Candidate (0)";

        // Where the tests place the game UI: below the CapturingWindow, also while it shows the candidate list.
        private static Vector2 GamePosition => new(Screen.width / 2f, Screen.height / 4f);

        // Away from the game UI and the CapturingWindow.
        private static readonly Vector2 s_anotherPosition = Vector2.one;

        // Each starts in the object picking mode, waiting for a click.
        private static readonly Dictionary<PickingState, Func<Task>> s_enterState = new()
        {
            { PickingState.WaitingForClick, () => Task.CompletedTask },
            { PickingState.CandidateListShown, () => ClickScreenAsync(GamePosition) },
        };

        // Each starts in the object picking mode, waiting for a click.
        private static readonly Dictionary<Exit, Func<Task>> s_exit = new()
        {
            { Exit.CancelButton, () => ClickAsync(CancelButtonName) },
            { Exit.AddVerifyActionButton, AddVerifyActionOfFirstCandidateAsync },
            { Exit.CaptureStopped, StopCaptureAsync },
        };

        // Each starts with the candidate list shown.
        private static readonly Dictionary<ListExit, Func<Task>> s_closeList = new()
        {
            { ListExit.CancelButtonOfList, () => ClickAsync(ListCancelButtonName) },
            { ListExit.AddVerifyActionButton, SelectFirstCandidateAndAddAsync },
        };

        private static readonly Dictionary<ClickedPosition, Func<Vector2>> s_clickedPositions = new()
        {
            { ClickedPosition.OnGameButton, () => GamePosition },
            { ClickedPosition.OnPositionWithAnotherCandidate, () => s_anotherPosition },
        };

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ReplayController.DisposeInstance();
            UkaiCanvas.DisposeInstance();
            CapturingWindow.ClearPlayerPrefs();
        }

        [TearDown]
        public async Task TearDown()
        {
            await CaptureController.DisposeInstanceAsync();
            ReplayController.DisposeInstance();
            UkaiCanvas.DisposeInstance();
        }

        private static async Task<Config> StartCaptureAsync(IEnumerable<IVerifyStrategy>? verifyStrategies = null,
            int channel = 0, bool showCapturingWindow = true)
        {
            var config = new Config
            {
                // The channel keeps the paths of the channels of one test apart.
                FilePath = PathHelper.CreateTemporaryFilePath($"{channel.ToString()}.yaml"),
                Channel = channel,
                ShowCapturingWindow = showCapturingWindow,
                TakeScreenshot = false,
            };
            if (verifyStrategies != null)
            {
                config.VerifyStrategies.Clear();
                config.VerifyStrategies.AddRange(verifyStrategies);
            }

            await CaptureController.Instance.StartCaptureAsync(config);
            await Awaitable.NextFrameAsync();
            return config;
        }

        private static async Task StopCaptureAsync()
        {
            await CaptureController.Instance.StopCaptureAsync();
            await Awaitable.NextFrameAsync();
        }

        // Every captured action except those the capture start writes.
        private static async Task<List<ReplayableAction>> StopCaptureAndReadActionsAsync(Config config)
        {
            await CaptureController.Instance.StopCaptureAsync(config.Channel);
            using var reader = new YamlReader(new Config { FilePath = config.FilePath, ReadForwardQueueSize = 1000 });
            reader.ReadForward();
            return reader.ReadForwardQueue.Where(x => x is not (InitializeAction or VerifyActiveSceneAction)).ToList();
        }

        private static RectTransform CreateGameRect(string name)
        {
            var canvas = new GameObject("Canvas").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            var rectTransform = new GameObject(name).AddComponent<RectTransform>();
            rectTransform.SetParent(canvas.transform, false);
            rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(0.5f, 0.25f); // GamePosition
            rectTransform.sizeDelta = new Vector2(200, 100);
            return rectTransform;
        }

        private static SpyButton CreateGameButton()
        {
            var gameObject = CreateGameRect("GameButton").gameObject;
            gameObject.AddComponent<Image>();
            gameObject.AddComponent<Button>();
            return gameObject.AddComponent<SpyButton>();
        }

        private static void CreateGameText(string text)
        {
            var component = CreateGameRect("GameText").gameObject.AddComponent<Text>();
            component.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            component.text = text;
        }

        private static async Task<GameObject> FindAsync(string name, bool reachable = true)
        {
            var result = await new GameObjectFinder().FindByNameAsync(name, reachable: reachable);
            return result.GameObject;
        }

        private static async Task ClickAsync(string name)
        {
            var result = await new GameObjectFinder().FindByNameAsync(name, interactable: true);
            await new UguiClickOperator().OperateAsync(result.GameObject, result.RaycastResult);
            await Awaitable.NextFrameAsync();
        }

        // Clicks what a pointer at the position reaches, as a user's click does: an operator given a GameObject sends
        // the click to it even when something covers it.
        private static async Task ClickScreenAsync(Vector2 screenPosition)
        {
            await Awaitable.NextFrameAsync(); // Graphics are hit only after their first render
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screenPosition },
                results);
            Assume.That(results, Is.Not.Empty);
            var receiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(results[0].gameObject);
            Assume.That(receiver, Is.Not.Null);

            await new UguiClickOperator().OperateAsync(receiver, results[0]);
            await Awaitable.NextFrameAsync();
        }

        private static async Task SelectFirstCandidateAndAddAsync()
        {
            await ClickAsync(FirstCandidateName);
            await ClickAsync(AddVerifyActionButtonName);
        }

        private static async Task AddVerifyActionOfFirstCandidateAsync()
        {
            await ClickScreenAsync(GamePosition);
            await SelectFirstCandidateAndAddAsync();
        }

        // Also false when no GameObject of the name exists under the UkaiCanvas.
        private static bool IsShown(string name)
        {
            return UkaiCanvas.GetInstance(0).CanvasRoot!.GetComponentsInChildren<Transform>(true)
                .Any(x => x.name == name && x.gameObject.activeInHierarchy);
        }

        // Every candidate of the list is a Toggle, and the Ukai UI shows no other Toggle while capturing.
        private static Toggle[] GetShownCandidates()
        {
            return UkaiCanvas.GetInstance(0).CanvasRoot!.GetComponentsInChildren<Toggle>();
        }

        private static string[] GetShownCandidateLabels()
        {
            return GetShownCandidates().Select(x => GetText(x.gameObject).text).ToArray();
        }

        // From the bottom left, clockwise.
        private static Vector3[] GetWorldCorners(GameObject gameObject)
        {
            var corners = new Vector3[4];
            ((RectTransform)gameObject.transform).GetWorldCorners(corners);
            return corners;
        }

        private static Text GetText(GameObject gameObject) => gameObject.GetComponentInChildren<Text>();

        private static string[] CreateLabels(int count, int length = 5)
        {
            return Enumerable.Range(0, count).Select(_ => new string('W', length)).ToArray();
        }

        private static async Task ScrollToEndAsync(ScrollRect scrollRect)
        {
            var paginator = new UguiScrollRectPaginator(scrollRect);
            await paginator.ResetAsync();
            while (paginator.HasNextPage())
            {
                await paginator.NextPageAsync();
            }
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickVerifyButtonInCaptureMode_EntersPickingMode()
        {
            await StartCaptureAsync();

            await ClickAsync(VerifyButtonName);

            Assert.That(IsShown(VerifyButtonName), Is.False, "Verify button");
            Assert.That(IsShown(StopButtonName), Is.False, "Stop button");
            Assert.That(IsShown(CancelButtonName), Is.True, "Cancel button");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickCancelButtonInPickingMode_ReturnsToCaptureMode()
        {
            var config = await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);

            await ClickAsync(CancelButtonName);

            Assert.That(IsShown(VerifyButtonName), Is.True, "Verify button");
            Assert.That(IsShown(StopButtonName), Is.True, "Stop button");
            Assert.That(IsShown(CancelButtonName), Is.False, "Cancel button");
            Assert.That(await StopCaptureAndReadActionsAsync(config), Is.Empty, "captured actions");
        }

        [TestCase(1)]
        [TestCase(3)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickScreenWithCandidatesInPickingMode_ShowsCandidateList(int candidateCount)
        {
            var labels = Enumerable.Range(0, candidateCount).Select(x => $"Label {x.ToString()}").ToArray();
            await StartCaptureAsync(new[] { new StubVerifyStrategy(labels) });
            await ClickAsync(VerifyButtonName);

            await ClickScreenAsync(GamePosition);

            var window = await FindAsync(WindowName);
            var list = await FindAsync(CandidateListName);
            var listCancelButton = await FindAsync(ListCancelButtonName);
            var addButton = await FindAsync(AddVerifyActionButtonName);
            var scrollBottom = GetWorldCorners(list.GetComponentInChildren<ScrollRect>().gameObject)[0].y;
            Assert.That(list, Is.WithinContainer((RectTransform)window.transform), "list in the CapturingWindow");
            Assert.That(GetShownCandidateLabels(), Is.EqualTo(labels), "labels");
            Assert.That(GetWorldCorners(listCancelButton)[1].y, Is.LessThanOrEqualTo(scrollBottom),
                "Cancel button below the list");
            Assert.That(GetWorldCorners(addButton)[1].y, Is.LessThanOrEqualTo(scrollBottom),
                "Add VerifyAction button below the list");
        }

        [TestCase(0)]
        [TestCase(1)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickScreenWithNoCandidatesInPickingMode_StaysInPickingModeWithoutList(
            int strategiesReturningNoCandidates)
        {
            var strategies = Enumerable.Range(0, strategiesReturningNoCandidates).Select(_ => new StubVerifyStrategy());
            var config = await StartCaptureAsync(strategies);
            await ClickAsync(VerifyButtonName);

            await ClickScreenAsync(GamePosition);

            Assert.That(IsShown(CandidateListName), Is.False, "list");
            Assert.That(IsShown(CancelButtonName), Is.True, "Cancel button");
            Assert.That(IsShown(VerifyButtonName), Is.False, "Verify button");
            Assert.That(IsShown(StopButtonName), Is.False, "Stop button");

            var stub = new StubVerifyStrategy();
            stub.SetCandidatesAt(s_anotherPosition, "Label");
            config.VerifyStrategies.Add(stub);
            await ClickScreenAsync(s_anotherPosition);
            Assert.That(GetShownCandidateLabels(), Is.EqualTo(new[] { "Label" }), "list after the following click");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SelectCandidateAndClickAddVerifyActionButton_CapturesVerifyTextActionAndReturnsToCaptureMode()
        {
            CreateGameText("Hello");
            var config = await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);

            await ClickAsync(FirstCandidateName);
            await ClickAsync(AddVerifyActionButtonName);

            Assert.That(IsShown(CandidateListName), Is.False, "list");
            Assert.That(IsShown(VerifyButtonName), Is.True, "Verify button");
            Assert.That(IsShown(StopButtonName), Is.True, "Stop button");
            Assert.That(IsShown(CancelButtonName), Is.False, "Cancel button");
            var actions = await StopCaptureAndReadActionsAsync(config);
            Assert.That(actions, Has.Exactly(1).Matches<ReplayableAction>(x =>
                x is VerifyTextAction { Expected: "Hello" }), "captured actions");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickCancelButtonOfCandidateList_ClosesListAndStaysInPickingMode()
        {
            var config = await StartCaptureAsync(new[] { new StubVerifyStrategy("Label") });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);

            await ClickAsync(ListCancelButtonName);

            Assert.That(IsShown(CandidateListName), Is.False, "list");
            Assert.That(IsShown(CancelButtonName), Is.True, "Cancel button");
            Assert.That(IsShown(VerifyButtonName), Is.False, "Verify button");
            Assert.That(IsShown(StopButtonName), Is.False, "Stop button");

            await ClickScreenAsync(GamePosition);
            Assert.That(GetShownCandidateLabels(), Is.EqualTo(new[] { "Label" }), "list after the following click");
            Assert.That(await StopCaptureAndReadActionsAsync(config), Is.Empty, "captured actions");
        }

        [TestCase(ClickedPosition.OnGameButton)]
        [TestCase(ClickedPosition.OnPositionWithAnotherCandidate)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickScreenWhileCandidateListShown_NothingHappens(ClickedPosition clickedPosition)
        {
            var spyButton = CreateGameButton();
            var stub = new StubVerifyStrategy("Label");
            stub.SetCandidatesAt(s_anotherPosition, "Another");
            var config = await StartCaptureAsync(new[] { stub });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);

            await ClickScreenAsync(s_clickedPositions[clickedPosition]());

            Assert.That(GetShownCandidateLabels(), Is.EqualTo(new[] { "Label" }), "labels");
            Assert.That(spyButton.ClickCount, Is.EqualTo(0), "clicks of the game Button");
            Assert.That(await StopCaptureAndReadActionsAsync(config), Is.Empty, "captured actions");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CandidateListShown_AddVerifyActionButtonIsInteractableOnlyWhileCandidateIsSelected()
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy("Label") });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);
            var addButton = (await FindAsync(AddVerifyActionButtonName)).GetComponent<Button>();
            Assert.That(addButton.interactable, Is.False, "while no candidate is selected");

            await ClickAsync(FirstCandidateName);

            Assert.That(addButton.interactable, Is.True, "after a candidate is selected");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickCancelButtonOfPickingModeWhileCandidateListShown_ClosesListAndReturnsToCaptureMode()
        {
            var config = await StartCaptureAsync(new[] { new StubVerifyStrategy("Label") });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);

            await ClickAsync(CancelButtonName);

            Assert.That(IsShown(CandidateListName), Is.False, "list");
            Assert.That(IsShown(VerifyButtonName), Is.True, "Verify button");
            Assert.That(IsShown(StopButtonName), Is.True, "Stop button");
            Assert.That(IsShown(CancelButtonName), Is.False, "Cancel button");
            Assert.That(await StopCaptureAndReadActionsAsync(config), Is.Empty, "captured actions");
        }

        [TestCase(PickingState.WaitingForClick)]
        [TestCase(PickingState.CandidateListShown)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task StopCaptureInPickingMode_ClosesCapturingWindow(PickingState state)
        {
            var spyButton = CreateGameButton();
            await StartCaptureAsync(new[] { new StubVerifyStrategy("Label") });
            await ClickAsync(VerifyButtonName);
            await s_enterState[state]();

            await StopCaptureAsync();

            Assert.That(IsShown(WindowName), Is.False, "CapturingWindow");
            await ClickScreenAsync(GamePosition);
            Assert.That(spyButton.ClickCount, Is.EqualTo(1), "clicks of the game Button");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task AddVerifyActionWhileMultipleChannelsCapturing_WritesVerifyTextActionToAllChannels()
        {
            CreateGameText("Hello");
            var config0 = await StartCaptureAsync();
            // Without its CapturingWindow: two windows would overlap, with GameObjects of the same names.
            var config1 = await StartCaptureAsync(channel: 1, showCapturingWindow: false);
            await ClickAsync(VerifyButtonName);

            await AddVerifyActionOfFirstCandidateAsync();

            var actions0 = await StopCaptureAndReadActionsAsync(config0);
            var actions1 = await StopCaptureAndReadActionsAsync(config1);
            Assert.That(actions0, Has.Exactly(1).Matches<ReplayableAction>(x =>
                x is VerifyTextAction { Expected: "Hello" }), "channel 0");
            Assert.That(actions1, Has.Exactly(1).Matches<ReplayableAction>(x =>
                x is VerifyTextAction { Expected: "Hello" }), "channel 1");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickScreenWithCandidatesFromMultipleStrategies_ListShowsCandidatesOfAllStrategies()
        {
            var strategies = new[] { new StubVerifyStrategy("A"), new StubVerifyStrategy("B", "C") };
            await StartCaptureAsync(strategies);
            await ClickAsync(VerifyButtonName);

            await ClickScreenAsync(GamePosition);

            Assert.That(GetShownCandidateLabels(), Is.EquivalentTo(new[] { "A", "B", "C" }));
        }

        [Test]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickScreenInPickingMode_PassesClickedScreenPositionToAllStrategies()
        {
            var spy0 = new SpyVerifyStrategy();
            var spy1 = new SpyVerifyStrategy();
            await StartCaptureAsync(new[] { spy0, spy1 });
            await ClickAsync(VerifyButtonName);

            await ClickScreenAsync(new Vector2(100, 200));

            Assert.That(spy0.ScreenPositions, Is.EqualTo(new[] { new Vector2(100, 200) }), "first strategy");
            Assert.That(spy1.ScreenPositions, Is.EqualTo(new[] { new Vector2(100, 200) }), "second strategy");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task AddVerifyActionOfCandidateOfFirstStrategy_CapturesByFirstStrategy()
        {
            var spy0 = new SpyVerifyStrategy("First");
            var spy1 = new SpyVerifyStrategy("Second");
            await StartCaptureAsync(new[] { spy0, spy1 });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);
            var candidate = GetShownCandidates().Single(x => GetText(x.gameObject).text == "First");

            await new UguiClickOperator().OperateAsync(candidate.gameObject);
            await ClickAsync(AddVerifyActionButtonName);

            Assert.That(spy0.CapturedCandidates.Select(x => x.Label), Is.EqualTo(new[] { "First" }), "first strategy");
            Assert.That(spy1.CapturedCandidates, Is.Empty, "second strategy");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task AddVerifyActionOfCandidateOfSecondStrategy_CapturesBySecondStrategy()
        {
            var spy0 = new SpyVerifyStrategy("First");
            var spy1 = new SpyVerifyStrategy("Second");
            await StartCaptureAsync(new[] { spy0, spy1 });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);
            var candidate = GetShownCandidates().Single(x => GetText(x.gameObject).text == "Second");

            await new UguiClickOperator().OperateAsync(candidate.gameObject);
            await ClickAsync(AddVerifyActionButtonName);

            Assert.That(spy1.CapturedCandidates.Select(x => x.Label), Is.EqualTo(new[] { "Second" }),
                "second strategy");
            Assert.That(spy0.CapturedCandidates, Is.Empty, "first strategy");
        }

        [TestCase(PickingState.WaitingForClick)]
        [TestCase(PickingState.CandidateListShown)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InPickingMode_SendNavigationEventsIsFalse(PickingState state)
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy("Label") });
            EventSystem.current.sendNavigationEvents = true;

            await ClickAsync(VerifyButtonName);
            await s_enterState[state]();

            Assert.That(EventSystem.current.sendNavigationEvents, Is.False);
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ExitPickingMode_RestoresSendNavigationEvents([Values] bool valueAtEntry, [Values] Exit exit)
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy("Label") });
            EventSystem.current.sendNavigationEvents = valueAtEntry;
            await ClickAsync(VerifyButtonName);

            await s_exit[exit]();

            Assert.That(EventSystem.current.sendNavigationEvents, Is.EqualTo(valueAtEntry));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickVerifyButtonWithoutEventSystem_ThrowsException()
        {
            await StartCaptureAsync();
            var verifyButton = await FindAsync(VerifyButtonName);
            Object.Destroy(EventSystem.current.gameObject);
            await Awaitable.NextFrameAsync();
            Assume.That(EventSystem.current, Is.Null);

            // uGUI catches the exception a click handler throws, and logs it.
            LogAssert.Expect(LogType.Exception, new Regex("EventSystem"));
            await new UguiClickOperator().OperateAsync(verifyButton);
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [TimeScale(0.5f)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InPickingMode_TimeScaleIsNotChanged()
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy("Label") });

            await ClickAsync(VerifyButtonName);
            Assert.That(Time.timeScale, Is.EqualTo(0.5f), "while waiting for a click");

            await ClickScreenAsync(GamePosition);
            Assert.That(Time.timeScale, Is.EqualTo(0.5f), "while the candidate list is shown");

            await ClickAsync(CancelButtonName);
            Assert.That(Time.timeScale, Is.EqualTo(0.5f), "after returning to capture mode");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickGameUiInPickingMode_GameUiDoesNotReceiveClick()
        {
            var spyButton = CreateGameButton();
            await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);

            await ClickScreenAsync(GamePosition);

            Assert.That(spyButton.ClickCount, Is.EqualTo(0));
        }

        [TestCase(Exit.CancelButton)]
        [TestCase(Exit.AddVerifyActionButton)]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickGameUiAfterExitingPickingMode_GameUiReceivesClick(Exit exit)
        {
            var spyButton = CreateGameButton();
            await StartCaptureAsync(new[] { new StubVerifyStrategy("Label") });
            await ClickAsync(VerifyButtonName);
            await s_exit[exit]();

            await ClickScreenAsync(GamePosition);

            Assert.That(spyButton.ClickCount, Is.EqualTo(1));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task AddVerifyActionAfterTimeElapsedInPickingMode_ReplayDoesNotWaitForElapsedTime()
        {
            CreateGameText("Hello");
            var config = await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);
            // The elapsed time is the input under test, so there is no transition to wait for; in real time, as
            // the timestamps of the actions are.
#pragma warning disable UTF4004
            await Task.Delay(TimeSpan.FromSeconds(3));
#pragma warning restore UTF4004
            await AddVerifyActionOfFirstCandidateAsync();
            Assume.That(await StopCaptureAndReadActionsAsync(config), Has.Exactly(1).InstanceOf<VerifyTextAction>());

            // The whole replay, which ends with the VerifyTextAction, takes less than the 1 second allowed between
            // the preceding action and the VerifyTextAction.
            var stopwatch = Stopwatch.StartNew();
            await ReplayController.Instance.StartReplayAsync(new Config
            {
                FilePath = config.FilePath,
                DelayMode = DelayMode.DelayByTimestamp,
                ShowActionSequenceWindow = false,
            });
            stopwatch.Stop();

            Assert.That(stopwatch.Elapsed.TotalSeconds, Is.LessThan(1d));
        }

        [Test]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Capturing_LayoutIsCorrect()
        {
            await StartCaptureAsync();
            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var window = await FindAsync(WindowName);
            var verifyButton = await FindAsync(VerifyButtonName);
            var stopButton = await FindAsync(StopButtonName);
            var progressText = await FindAsync("ProgressText", reachable: false);
            Assert.That(verifyButton, Is.WithinContainer((RectTransform)window.transform),
                "Verify button in the CapturingWindow");
            Assert.That(stopButton, Is.WithinContainer((RectTransform)window.transform),
                "Stop button in the CapturingWindow");
            Assert.That(new[] { verifyButton, stopButton, progressText }, Is.Not.Overlapping, "overlap");
            Assert.That(GetText(verifyButton), Is.Not.TextOverflowing, "text of the Verify button");
            Assert.That(GetText(stopButton), Is.Not.TextOverflowing, "text of the Stop button");
        }

        [Test]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InPickingMode_LayoutIsCorrect()
        {
            await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);
            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var window = await FindAsync(WindowName);
            var cancelButton = await FindAsync(CancelButtonName);
            var progressText = await FindAsync("ProgressText", reachable: false);
            Assert.That(cancelButton, Is.WithinContainer((RectTransform)window.transform),
                "Cancel button in the CapturingWindow");
            Assert.That(new[] { cancelButton, progressText }, Is.Not.Overlapping, "overlap");
            Assert.That(GetText(cancelButton), Is.Not.TextOverflowing, "text of the Cancel button");
        }

        [TestCase(1, 5)]
        [TestCase(3, 5)]
        [TestCase(31, 5)]
        [TestCase(1, 200)]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CandidateListShown_LayoutIsCorrect(int candidateCount, int labelLength)
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateLabels(candidateCount, labelLength)) });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);
            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var window = await FindAsync(WindowName);
            var list = await FindAsync(CandidateListName);
            var listCancelButton = await FindAsync(ListCancelButtonName);
            var addButton = await FindAsync(AddVerifyActionButtonName);
            var progressText = await FindAsync("ProgressText", reachable: false);
            var candidates = GetShownCandidates();
            Assume.That(candidates, Has.Length.EqualTo(candidateCount));
            Assert.That(window, Is.WithinScreen, "CapturingWindow in the screen");
            Assert.That(list, Is.WithinContainer((RectTransform)window.transform), "list in the CapturingWindow");
            Assert.That(listCancelButton, Is.WithinContainer((RectTransform)window.transform),
                "Cancel button in the CapturingWindow");
            Assert.That(addButton, Is.WithinContainer((RectTransform)window.transform),
                "Add VerifyAction button in the CapturingWindow");
            // With the ProgressText, which is above the list: the constraint takes two or more elements, and the
            // list has one candidate in some cases.
            Assert.That(candidates.Select(x => x.gameObject).Append(progressText).ToArray(), Is.Not.Overlapping,
                "overlap");
            Assert.That(candidates.Select(x => GetText(x.gameObject)).ToArray(), Is.All.Not.TextOverflowing,
                "labels");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [Timeout(30000)] // The helper that scrolls to the end has no time limit
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CandidateListWithManyCandidates_ScrollsVertically()
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateLabels(31)) });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);
            var scrollRect = (await FindAsync(CandidateListName)).GetComponentInChildren<ScrollRect>();
            var lastCandidate = GetShownCandidates().Last();
            Assume.That(lastCandidate, Is.Not.WithinContainer(scrollRect.viewport).Vertically());

            await ScrollToEndAsync(scrollRect);
            Canvas.ForceUpdateCanvases();

            Assert.That(lastCandidate, Is.WithinContainer(scrollRect.viewport).Vertically());
        }

        [TestCase(ListExit.CancelButtonOfList)]
        [TestCase(ListExit.AddVerifyActionButton)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CloseCandidateList_CapturingWindowShrinks(ListExit exit)
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy("Label") });
            var window = (RectTransform)(await FindAsync(WindowName)).transform;
            var heightBeforeList = window.rect.height;
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);
            Assert.That(window.rect.height, Is.GreaterThan(heightBeforeList), "while the list is shown");

            await s_closeList[exit]();

            Assert.That(window.rect.height, Is.EqualTo(heightBeforeList), "after the list is closed");
        }

        [Test]
        [Category("Integration")]
        [Category("VisualVerification")]
        [Description("After running this test, verify the screenshots from the following perspectives: " +
                     "The Verify button is displayed beside the Stop button; " +
                     "text/background contrast of both buttons; " +
                     "font size, style, and family of the Verify button match the Stop button; " +
                     "no distortion or unintended clipping")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Capturing_VerifyButtonIsDisplayedBesideStopButton()
        {
            await StartCaptureAsync();

            await ScreenshotHelper.TakeScreenshotAsync();
        }

        [Test]
        [Category("Integration")]
        [Category("VisualVerification")]
        [Description("After running this test, verify the screenshots from the following perspectives: " +
                     "The Cancel button is displayed where the Verify and Stop buttons were; " +
                     "text/background contrast and typography of the Cancel button; " +
                     "the game screen behind the transparent Image is visible without tint or dimming; " +
                     "no distortion or unintended clipping")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InPickingMode_CancelButtonIsDisplayedInPlaceOfVerifyAndStopButtons()
        {
            CreateGameText("Hello");
            await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);

            await ScreenshotHelper.TakeScreenshotAsync();
        }

        [Test]
        [Category("Integration")]
        [Category("VisualVerification")]
        [Description("After running this test, verify the screenshots from the following perspectives: " +
                     "With 3 candidates, one of them selected: each label is legible (text/background contrast), " +
                     "glyphs render, font size, style, and family are consistent across the items; " +
                     "the selected candidate is distinguishable from the others; " +
                     "the Cancel button and the Add VerifyAction button are displayed below the list; " +
                     "no distortion or unintended clipping")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CandidateListShown_CandidateLabelsAreLegible()
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy("Title: Hello", "Score: 100", "Hint: <b>Tap</b>") });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);
            await ClickAsync(FirstCandidateName);
            // The Toggle cross-fades the selection in real time, and exposes no state to wait for.
#pragma warning disable UTF4004
            await Task.Delay(TimeSpan.FromSeconds(0.2));
#pragma warning restore UTF4004

            await ScreenshotHelper.TakeScreenshotAsync();
        }
    }
}
