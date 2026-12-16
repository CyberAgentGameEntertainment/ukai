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
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using Ukai.Internals;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using Ukai.VerifyStrategies;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;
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
            InputDialogShown,
        }

        public enum Exit
        {
            CancelButton,
            OkButtonOfInputDialog,
            CaptureStopped,
        }

        public enum Modal
        {
            CandidateList,
            InputDialog,
        }

        public enum ClickedPosition
        {
            OnGameButton,
            OnPositionWithOtherCandidates,
            OnCancelButtonOfCapturingWindow,
        }

        public enum ScreenArea
        {
            Center,
            NearBottomLeftCorner,
            NearBottomRightCorner,
            NearTopLeftCorner,
            NearTopRightCorner,
        }

        private const string WindowName = "CapturingWindow(Clone)";
        private const string VerifyButtonName = "VerifyButton";
        private const string StopButtonName = "StopButton";
        private const string CancelButtonName = "CancelButton";
        private const string ProgressTextName = "ProgressText";
        private const string ListName = "VerifyCandidateList(Clone)";
        private const string ListPanelName = "CandidateListPanel";
        private const string ListHeaderName = "CandidateListHeader";
        private const string FirstCandidateName = "Candidate (0)";
        private const string DialogName = "VerifyExpectedDialog(Clone)";
        private const string DialogPanelName = "DialogPanel";
        private const string DialogTitleName = "DialogTitle";
        private const string TargetPathName = "TargetPath";
        private const string InputFieldName = "ExpectedInputField";
        private const string DialogCancelButtonName = "ExpectedCancelButton";
        private const string OkButtonName = "ExpectedOkButton";
        private const string PickingMessage = "Verify mode:\nPick verify object";

        // Where the tests place the game UI: below the CapturingWindow.
        private static Vector2 GamePosition => new(Screen.width / 2f, Screen.height / 4f);

        // Where the tests click to show the candidate list: its frame covers neither the game UI nor the
        // CapturingWindow.
        private static Vector2 ListPosition => new(Screen.width * 0.75f, Screen.height * 0.6f);

        // Away from the game UI, the CapturingWindow, and the candidate list shown at ListPosition.
        private static readonly Vector2 s_anotherPosition = Vector2.one;

        private static readonly Vector2EqualityComparer s_withinOnePixel = new(1f);

        // Each starts in the object picking mode, waiting for a click, with two or more candidates at ListPosition.
        private static readonly Dictionary<PickingState, Func<Task>> s_enterState = new()
        {
            { PickingState.WaitingForClick, () => Task.CompletedTask },
            { PickingState.CandidateListShown, () => ClickScreenAsync(ListPosition) },
            { PickingState.InputDialogShown, ShowInputDialogOfFirstCandidateAsync },
        };

        // Each starts in the object picking mode, waiting for a click, with two or more candidates at ListPosition.
        private static readonly Dictionary<Exit, Func<Task>> s_exit = new()
        {
            { Exit.CancelButton, () => ClickAsync(CancelButtonName) },
            { Exit.OkButtonOfInputDialog, ClickOkOfFirstCandidateAsync },
            { Exit.CaptureStopped, StopCaptureAsync },
        };

        private static readonly Dictionary<Modal, PickingState> s_stateOfModal = new()
        {
            { Modal.CandidateList, PickingState.CandidateListShown },
            { Modal.InputDialog, PickingState.InputDialogShown },
        };

        private static readonly Dictionary<ClickedPosition, Func<Vector2>> s_clickedPositions = new()
        {
            { ClickedPosition.OnGameButton, () => GamePosition },
            { ClickedPosition.OnPositionWithOtherCandidates, () => s_anotherPosition },
            { ClickedPosition.OnCancelButtonOfCapturingWindow, () => GetScreenPosition(CancelButtonName) },
        };

        private static readonly Dictionary<ScreenArea, Func<Vector2>> s_screenAreas = new()
        {
            { ScreenArea.Center, () => new Vector2(Screen.width / 2f, Screen.height / 2f) },
            { ScreenArea.NearBottomLeftCorner, () => new Vector2(1, 1) },
            { ScreenArea.NearBottomRightCorner, () => new Vector2(Screen.width - 1, 1) },
            { ScreenArea.NearTopLeftCorner, () => new Vector2(1, Screen.height - 1) },
            { ScreenArea.NearTopRightCorner, () => new Vector2(Screen.width - 1, Screen.height - 1) },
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

        // Candidates of the values "Value 0", "Value 1", ... and the paths "/Path/0", "/Path/1", ...
        private static VerifyCandidate[] CreateCandidates(int count)
        {
            return Enumerable.Range(0, count)
                .Select(x => new VerifyCandidate($"/Path/{x.ToString()}", $"Value {x.ToString()}")).ToArray();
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

        // Its path is "/Canvas/GameText".
        private static Text CreateGameText(string text)
        {
            var component = CreateGameRect("GameText").gameObject.AddComponent<Text>();
            component.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            component.text = text;
            return component;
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
        // the click to it even when something covers it. Nothing is clicked when what the pointer reaches handles
        // no click.
        private static async Task ClickScreenAsync(Vector2 screenPosition)
        {
            await Awaitable.NextFrameAsync(); // Graphics are hit only after their first render
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screenPosition },
                results);
            Assume.That(results, Is.Not.Empty);
            var receiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(results[0].gameObject);
            if (receiver != null)
            {
                await new UguiClickOperator().OperateAsync(receiver, results[0]);
            }

            await Awaitable.NextFrameAsync();
        }

        private static async Task ShowInputDialogOfFirstCandidateAsync()
        {
            await ClickScreenAsync(ListPosition);
            await ClickAsync(FirstCandidateName);
        }

        private static async Task ClickOkOfFirstCandidateAsync()
        {
            await ShowInputDialogOfFirstCandidateAsync();
            await ClickAsync(OkButtonName);
        }

        // Clicks the game text, which is the only candidate there, and the OK button of its input dialog.
        private static async Task ClickOkOfGameTextAsync()
        {
            await ClickScreenAsync(GamePosition);
            await ClickAsync(OkButtonName);
        }

        private static Transform? FindInUkaiCanvas(string name)
        {
            return UkaiCanvas.GetInstance(0).CanvasRoot!.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(x => x.name == name && x.gameObject.activeInHierarchy);
        }

        // Also false when no GameObject of the name exists under the UkaiCanvas.
        private static bool IsShown(string name) => FindInUkaiCanvas(name) != null;

        // The center of the GameObject under the UkaiCanvas, which is an overlay: its world positions are screen
        // positions.
        private static Vector2 GetScreenPosition(string name)
        {
            var corners = new Vector3[4];
            ((RectTransform)FindInUkaiCanvas(name)!).GetWorldCorners(corners);
            return (corners[0] + corners[2]) / 2;
        }

        // Every Button of the list frame is a list item.
        private static Button[] GetShownItems()
        {
            return FindInUkaiCanvas(ListPanelName)!.GetComponentsInChildren<Button>();
        }

        private static string[] GetShownItemTexts()
        {
            return GetShownItems().Select(x => GetText(x.gameObject).text).ToArray();
        }

        private static Text GetText(GameObject gameObject) => gameObject.GetComponentInChildren<Text>();

        private static async Task<string> GetTextAsync(string name)
        {
            return (await FindAsync(name, reachable: false)).GetComponent<Text>().text;
        }

        private static async Task<string> GetInputFieldTextAsync()
        {
            return (await FindAsync(InputFieldName)).GetComponent<InputField>().text;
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

            Assert.That(IsShown(ListName), Is.False, "list");
            Assert.That(IsShown(DialogName), Is.False, "input dialog");
            Assert.That(IsShown(CancelButtonName), Is.True, "Cancel button");
            Assert.That(IsShown(VerifyButtonName), Is.False, "Verify button");
            Assert.That(IsShown(StopButtonName), Is.False, "Stop button");

            var stub = new StubVerifyStrategy();
            stub.SetCandidatesAt(s_anotherPosition, CreateCandidates(2));
            config.VerifyStrategies.Add(stub);
            await ClickScreenAsync(s_anotherPosition);
            Assert.That(IsShown(ListName), Is.True, "list after the following click");
        }

        [TestCase(1, 0)]
        [TestCase(0, 1)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickScreenWithOneCandidateInPickingMode_ShowsInputDialogWithoutList(
            int candidatesOfFirstStrategy, int candidatesOfSecondStrategy)
        {
            var candidate = new VerifyCandidate("/Canvas/GameText", "Hello");
            var strategies = new[]
            {
                new StubVerifyStrategy(Enumerable.Repeat(candidate, candidatesOfFirstStrategy).ToArray()),
                new StubVerifyStrategy(Enumerable.Repeat(candidate, candidatesOfSecondStrategy).ToArray()),
            };
            await StartCaptureAsync(strategies);
            await ClickAsync(VerifyButtonName);

            await ClickScreenAsync(GamePosition);

            Assert.That(IsShown(ListName), Is.False, "list");
            Assert.That(await GetTextAsync(DialogTitleName), Is.EqualTo("Enter expected value"), "header");
            Assert.That(await GetTextAsync(TargetPathName), Is.EqualTo("/Canvas/GameText"), "second line");
            Assert.That(await GetInputFieldTextAsync(), Is.EqualTo("Hello"), "InputField");
            Assert.That(GetText(await FindAsync(DialogCancelButtonName)).text, Is.EqualTo("Cancel"), "Cancel button");
            Assert.That(GetText(await FindAsync(OkButtonName)).text, Is.EqualTo("OK"), "OK button");
        }

        [TestCase(2)]
        [TestCase(3)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickScreenWithTwoOrMoreCandidatesInPickingMode_ShowsCandidateList(int candidateCount)
        {
            var expected = Enumerable.Range(0, candidateCount)
                .Select(x => $"Value {x.ToString()} (/Path/{x.ToString()})").ToArray();
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(candidateCount)) });
            await ClickAsync(VerifyButtonName);

            await ClickScreenAsync(ListPosition);

            Assert.That(await GetTextAsync(ListHeaderName), Is.EqualTo("Select verify object"), "header");
            Assert.That(GetShownItemTexts(), Is.EqualTo(expected), "items");
            Assert.That(IsShown(DialogName), Is.False, "input dialog");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickScreenWithCandidatesFromMultipleStrategies_ListShowsCandidatesOfAllStrategies()
        {
            var strategies = new[]
            {
                new StubVerifyStrategy(new VerifyCandidate("/A", "a")),
                new StubVerifyStrategy(new VerifyCandidate("/B", "b"), new VerifyCandidate("/C", "c")),
            };
            await StartCaptureAsync(strategies);
            await ClickAsync(VerifyButtonName);

            await ClickScreenAsync(ListPosition);

            Assert.That(GetShownItemTexts(), Is.EquivalentTo(new[] { "a (/A)", "b (/B)", "c (/C)" }));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickScreenWithTwoOrMoreCandidatesInPickingMode_ListPivotIsAtClickedPosition()
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(2)) });
            await ClickAsync(VerifyButtonName);

            await ClickScreenAsync(ListPosition);

            var panel = await FindAsync(ListPanelName, reachable: false);
            Assert.That((Vector2)panel.transform.position, Is.EqualTo(ListPosition).Using(s_withinOnePixel));
        }

        [TestCase(0)]
        [TestCase(2)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickCandidateInList_ClosesListAndShowsInputDialogOfClickedCandidate(int clickedIndex)
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(3)) });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(ListPosition);

            await ClickAsync($"Candidate ({clickedIndex.ToString()})");

            Assert.That(IsShown(ListName), Is.False, "list");
            Assert.That(await GetTextAsync(TargetPathName), Is.EqualTo($"/Path/{clickedIndex.ToString()}"),
                "second line");
            Assert.That(await GetInputFieldTextAsync(), Is.EqualTo($"Value {clickedIndex.ToString()}"), "InputField");
        }

        [TestCase(ClickedPosition.OnGameButton)]
        [TestCase(ClickedPosition.OnPositionWithOtherCandidates)]
        [TestCase(ClickedPosition.OnCancelButtonOfCapturingWindow)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOutsideCandidateListFrame_ClosesListAndStaysInPickingMode(
            ClickedPosition clickedPosition)
        {
            var spyButton = CreateGameButton();
            var spy = new SpyVerifyStrategy(CreateCandidates(2));
            var config = await StartCaptureAsync(new[] { spy });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(ListPosition);

            await ClickScreenAsync(s_clickedPositions[clickedPosition]());

            Assert.That(IsShown(ListName), Is.False, "list");
            Assert.That(IsShown(DialogName), Is.False, "input dialog");
            Assert.That(IsShown(CancelButtonName), Is.True, "Cancel button");
            Assert.That(IsShown(VerifyButtonName), Is.False, "Verify button");
            Assert.That(IsShown(StopButtonName), Is.False, "Stop button");
            Assert.That(spyButton.ClickCount, Is.EqualTo(0), "clicks of the game Button");
            Assert.That(spy.ScreenPositions, Is.EqualTo(new[] { ListPosition }), "positions candidates are found at");

            await ClickScreenAsync(ListPosition);
            Assert.That(IsShown(ListName), Is.True, "list after the following click");
            Assert.That(await StopCaptureAndReadActionsAsync(config), Is.Empty, "captured actions");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickHeaderOfCandidateList_NothingHappens()
        {
            var spy = new SpyVerifyStrategy(CreateCandidates(2));
            await StartCaptureAsync(new[] { spy });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(ListPosition);

            await ClickScreenAsync(GetScreenPosition(ListHeaderName));

            Assert.That(GetShownItemTexts(), Has.Length.EqualTo(2), "items");
            Assert.That(IsShown(DialogName), Is.False, "input dialog");
            Assert.That(spy.ScreenPositions, Is.EqualTo(new[] { ListPosition }), "positions candidates are found at");
        }

        [TestCase(1, DialogName)]
        [TestCase(2, ListName)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickCancelButtonOfInputDialog_ClosesDialogAndStaysInPickingModeWithoutList(
            int candidateCount, string modalOfFollowingClick)
        {
            var config = await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(candidateCount)) });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(ListPosition);
            await ClickEachShownAsync(Enumerable.Repeat(FirstCandidateName, candidateCount - 1));

            await ClickAsync(DialogCancelButtonName);

            Assert.That(IsShown(DialogName), Is.False, "input dialog");
            Assert.That(IsShown(ListName), Is.False, "list");
            Assert.That(IsShown(CancelButtonName), Is.True, "Cancel button");
            Assert.That(IsShown(VerifyButtonName), Is.False, "Verify button");
            Assert.That(IsShown(StopButtonName), Is.False, "Stop button");

            await ClickScreenAsync(ListPosition);
            Assert.That(IsShown(modalOfFollowingClick), Is.True, "modal after the following click");
            Assert.That(await StopCaptureAndReadActionsAsync(config), Is.Empty, "captured actions");
        }

        private static async Task ClickEachShownAsync(IEnumerable<string> names)
        {
            foreach (var name in names)
            {
                await ClickAsync(name);
            }
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkButtonOfInputDialog_CapturesVerifyTextActionAndReturnsToCaptureMode()
        {
            CreateGameText("Hello");
            var config = await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);

            await ClickAsync(OkButtonName);

            Assert.That(IsShown(DialogName), Is.False, "input dialog");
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
        public async Task ClickOutsideInputDialog_NothingHappens()
        {
            var spyButton = CreateGameButton();
            var config = await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(1)) });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(s_anotherPosition);

            await ClickScreenAsync(GamePosition);

            Assert.That(IsShown(DialogName), Is.True, "input dialog");
            Assert.That(spyButton.ClickCount, Is.EqualTo(0), "clicks of the game Button");
            Assert.That(await StopCaptureAndReadActionsAsync(config), Is.Empty, "captured actions");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkButtonOfInputDialogAfterTextDestroyed_LogsWarningAndReturnsToCaptureModeWithoutCapturing()
        {
            var gameText = CreateGameText("Hello");
            var config = await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);
            Object.DestroyImmediate(gameText.gameObject);
            LogAssert.Expect(LogType.Warning, new Regex("/Canvas/GameText"));

            await ClickAsync(OkButtonName);

            Assert.That(IsShown(DialogName), Is.False, "input dialog");
            Assert.That(IsShown(VerifyButtonName), Is.True, "Verify button");
            Assert.That(IsShown(StopButtonName), Is.True, "Stop button");
            Assert.That(IsShown(CancelButtonName), Is.False, "Cancel button");
            Assert.That(await StopCaptureAndReadActionsAsync(config), Is.Empty, "captured actions");
        }

        [TestCase(PickingState.WaitingForClick)]
        [TestCase(PickingState.CandidateListShown)]
        [TestCase(PickingState.InputDialogShown)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task StopCaptureInPickingMode_ClosesCapturingWindowAndShownModal(PickingState state)
        {
            var spyButton = CreateGameButton();
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(2)) });
            await ClickAsync(VerifyButtonName);
            await s_enterState[state]();

            await StopCaptureAsync();

            Assert.That(IsShown(WindowName), Is.False, "CapturingWindow");
            Assert.That(IsShown(ListName), Is.False, "list");
            Assert.That(IsShown(DialogName), Is.False, "input dialog");
            await ClickScreenAsync(GamePosition);
            Assert.That(spyButton.ClickCount, Is.EqualTo(1), "clicks of the game Button");
        }

        [TestCase(Modal.CandidateList)]
        [TestCase(Modal.InputDialog)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CandidateListOrInputDialogShown_CancelButtonOfCapturingWindowIsNotReachable(Modal modal)
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(2)) });
            await ClickAsync(VerifyButtonName);
            await new GameObjectFinder().FindByNameAsync(CancelButtonName); // reachable without a modal
            await s_enterState[s_stateOfModal[modal]]();

            try
            {
                await new GameObjectFinder(0.1d).FindByNameAsync(CancelButtonName);
                Assert.Fail("Expected exception was not thrown");
            }
            catch (TimeoutException expectedException)
            {
                Assert.That(expectedException.Message, Does.Contain("not reachable"));
            }
        }

        [TestCase(PickingState.WaitingForClick)]
        [TestCase(PickingState.CandidateListShown)]
        [TestCase(PickingState.InputDialogShown)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InPickingMode_TextShowsPickVerifyObjectMessage(PickingState state)
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(2)) });

            await ClickAsync(VerifyButtonName);
            await s_enterState[state]();

            Assert.That(await GetTextAsync(ProgressTextName), Is.EqualTo(PickingMessage));
        }

        // The strategy is a stub, which captures nothing: capturing an action shows it in the text.
        [TestCase(Exit.CancelButton)]
        [TestCase(Exit.OkButtonOfInputDialog)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ExitPickingMode_ClearsText(Exit exit)
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(2)) });
            await ClickAsync(VerifyButtonName);

            await s_exit[exit]();

            Assert.That(await GetTextAsync(ProgressTextName), Is.Empty);
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowAndCloseCandidateListAndInputDialog_CapturingWindowSizeIsNotChanged()
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(2)) });
            var window = (RectTransform)(await FindAsync(WindowName)).transform;
            var expected = window.rect.size;

            await ClickAsync(VerifyButtonName);
            Assert.That(window.rect.size, Is.EqualTo(expected), "while waiting for a click");

            await ClickScreenAsync(ListPosition);
            Assert.That(window.rect.size, Is.EqualTo(expected), "while the list is shown");

            await ClickAsync(FirstCandidateName);
            Assert.That(window.rect.size, Is.EqualTo(expected), "while the input dialog is shown");

            await ClickAsync(OkButtonName);
            Assert.That(window.rect.size, Is.EqualTo(expected), "after returning to capture mode");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Capturing_CapturingWindowWidthEqualsWidthOfCaptureDialogAndReplayDialog()
        {
            await StartCaptureAsync();

            var window = (RectTransform)(await FindAsync(WindowName)).transform;
            Assert.That(window.rect.width, Is.EqualTo(528f)); // the panels of CaptureDialog and ReplayDialog
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task GameTextChangedAfterClick_InputFieldShowsStringAtClick()
        {
            var gameText = CreateGameText("Before");
            await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);

            gameText.text = "After";
            await Awaitable.NextFrameAsync();

            Assert.That(await GetInputFieldTextAsync(), Is.EqualTo("Before"));
        }

        [TestCase("Hello")]
        [TestCase("")]
        [TestCase("Line1\nLine2")]
        [TestCase("<b>Score</b>: 100")]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkButtonOfInputDialogWithoutEditing_CapturesInitialValueAsExpected(string value)
        {
            var candidate = new VerifyCandidate(string.Empty, value);
            var spy = new SpyVerifyStrategy(candidate);
            await StartCaptureAsync(new[] { spy });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);

            await ClickAsync(OkButtonName);

            Assert.That(spy.Captures, Is.EqualTo(new[] { (candidate, value) }));
        }

        [TestCase("World")]
        [TestCase("")]
        [TestCase("Line1\nLine2")]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkButtonOfInputDialogAfterEditing_CapturesEditedStringAsExpected(string edited)
        {
            var candidate = new VerifyCandidate(string.Empty, "Hello");
            var spy = new SpyVerifyStrategy(candidate);
            await StartCaptureAsync(new[] { spy });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);
            await new UguiTextInputOperator().OperateAsync(await FindAsync(InputFieldName), edited);

            await ClickAsync(OkButtonName);

            Assert.That(spy.Captures, Is.EqualTo(new[] { (candidate, edited) }));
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

        [TestCase(0)]
        [TestCase(1)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkButtonForCandidateOfFirstStrategy_CapturesByFirstStrategy(
            int candidatesOfSecondStrategy)
        {
            var first = new VerifyCandidate("/First", "first");
            var spy0 = new SpyVerifyStrategy(first);
            var spy1 = new SpyVerifyStrategy(Enumerable.Repeat(new VerifyCandidate("/Second", "second"),
                candidatesOfSecondStrategy).ToArray());
            await StartCaptureAsync(new[] { spy0, spy1 });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(ListPosition);
            // The list is shown only with the candidate of the second strategy.
            await ClickEachListItemAsync(Enumerable.Repeat("first (/First)", candidatesOfSecondStrategy));

            await ClickAsync(OkButtonName);

            Assert.That(spy0.Captures, Is.EqualTo(new[] { (first, "first") }), "first strategy");
            Assert.That(spy1.Captures, Is.Empty, "second strategy");
        }

        [TestCase(0)]
        [TestCase(1)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkButtonForCandidateOfSecondStrategy_CapturesBySecondStrategy(
            int candidatesOfFirstStrategy)
        {
            var second = new VerifyCandidate("/Second", "second");
            var spy0 = new SpyVerifyStrategy(Enumerable.Repeat(new VerifyCandidate("/First", "first"),
                candidatesOfFirstStrategy).ToArray());
            var spy1 = new SpyVerifyStrategy(second);
            await StartCaptureAsync(new[] { spy0, spy1 });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(ListPosition);
            // The list is shown only with the candidate of the first strategy.
            await ClickEachListItemAsync(Enumerable.Repeat("second (/Second)", candidatesOfFirstStrategy));

            await ClickAsync(OkButtonName);

            Assert.That(spy1.Captures, Is.EqualTo(new[] { (second, "second") }), "second strategy");
            Assert.That(spy0.Captures, Is.Empty, "first strategy");
        }

        private static async Task ClickEachListItemAsync(IEnumerable<string> itemTexts)
        {
            foreach (var itemText in itemTexts)
            {
                var result = await new GameObjectFinder().FindByMatcherAsync(new ButtonMatcher(text: itemText),
                    interactable: true);
                await new UguiClickOperator().OperateAsync(result.GameObject, result.RaycastResult);
                await Awaitable.NextFrameAsync();
            }
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkButtonOfInputDialogWhileMultipleChannelsCapturing_WritesVerifyTextActionToAllChannels()
        {
            CreateGameText("Hello");
            var config0 = await StartCaptureAsync();
            // Without its CapturingWindow: two windows would overlap, with GameObjects of the same names.
            var config1 = await StartCaptureAsync(channel: 1, showCapturingWindow: false);
            await ClickAsync(VerifyButtonName);

            await ClickOkOfGameTextAsync();

            var actions0 = await StopCaptureAndReadActionsAsync(config0);
            var actions1 = await StopCaptureAndReadActionsAsync(config1);
            Assert.That(actions0, Has.Exactly(1).Matches<ReplayableAction>(x =>
                x is VerifyTextAction { Expected: "Hello" }), "channel 0");
            Assert.That(actions1, Has.Exactly(1).Matches<ReplayableAction>(x =>
                x is VerifyTextAction { Expected: "Hello" }), "channel 1");
        }

        [TestCase(PickingState.WaitingForClick)]
        [TestCase(PickingState.CandidateListShown)]
        [TestCase(PickingState.InputDialogShown)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InPickingMode_SendNavigationEventsIsFalse(PickingState state)
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(2)) });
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
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(2)) });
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
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(2)) });

            await ClickAsync(VerifyButtonName);
            Assert.That(Time.timeScale, Is.EqualTo(0.5f), "while waiting for a click");

            await ClickScreenAsync(ListPosition);
            Assert.That(Time.timeScale, Is.EqualTo(0.5f), "while the candidate list is shown");

            await ClickAsync(FirstCandidateName);
            Assert.That(Time.timeScale, Is.EqualTo(0.5f), "while the input dialog is shown");

            await ClickAsync(DialogCancelButtonName);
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
        [TestCase(Exit.OkButtonOfInputDialog)]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickGameUiAfterExitingPickingMode_GameUiReceivesClick(Exit exit)
        {
            var spyButton = CreateGameButton();
            await StartCaptureAsync(new[] { new StubVerifyStrategy(CreateCandidates(2)) });
            await ClickAsync(VerifyButtonName);
            await s_exit[exit]();

            await ClickScreenAsync(GamePosition);

            Assert.That(spyButton.ClickCount, Is.EqualTo(1));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkButtonOfInputDialogAfterTimeElapsedInPickingMode_ReplayDoesNotWaitForElapsedTime()
        {
            CreateGameText("Hello");
            var config = await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);
            // The elapsed time is the input under test, so there is no transition to wait for; in real time, as
            // the timestamps of the actions are.
#pragma warning disable UTF4004
            await Task.Delay(TimeSpan.FromSeconds(3));
#pragma warning restore UTF4004
            await ClickOkOfGameTextAsync();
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
            var progressText = await FindAsync(ProgressTextName, reachable: false);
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
            var progressText = await FindAsync(ProgressTextName, reachable: false);
            Assert.That(cancelButton, Is.WithinContainer((RectTransform)window.transform),
                "Cancel button in the CapturingWindow");
            Assert.That(new[] { cancelButton, progressText }, Is.Not.Overlapping, "overlap");
            Assert.That(GetText(cancelButton), Is.Not.TextOverflowing, "text of the Cancel button");
            Assert.That(progressText, Is.Not.TextOverflowing, "text of the object picking mode");
        }

        private static readonly TestCaseData[] s_listLayouts =
        {
            new(ScreenArea.Center, "Value", "/Path"),
            new(ScreenArea.NearBottomLeftCorner, "Value", "/Path"),
            new(ScreenArea.NearBottomRightCorner, "Value", "/Path"),
            new(ScreenArea.NearTopLeftCorner, "Value", "/Path"),
            new(ScreenArea.NearTopRightCorner, "Value", "/Path"),
            // 100 characters: 3 items of them wrap, and still fit the screen.
            new TestCaseData(ScreenArea.Center, new string('W', 100), "/Path")
                .SetName("{m}(Center, value of 100 characters)"),
            new(ScreenArea.Center, "Line1\nLine2", "/Path"),
            new TestCaseData(ScreenArea.Center, "Value", new string('W', 100))
                .SetName("{m}(Center, path of 100 characters)"),
        };

        [TestCaseSource(nameof(s_listLayouts))]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CandidateListShown_LayoutIsCorrect(ScreenArea clickedArea, string value, string path)
        {
            var candidates = Enumerable.Repeat(new VerifyCandidate(path, value), 3).ToArray();
            await StartCaptureAsync(new[] { new StubVerifyStrategy(candidates) });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(s_screenAreas[clickedArea]());
            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var panel = await FindAsync(ListPanelName, reachable: false);
            var header = await FindAsync(ListHeaderName, reachable: false);
            var items = GetShownItems().Select(x => x.gameObject).ToArray();
            Assume.That(items, Has.Length.EqualTo(3));
            Assert.That(panel, Is.WithinScreen, "list frame in the screen");
            Assert.That(items.Append(header).ToArray(), Is.All.WithinContainer((RectTransform)panel.transform),
                "header and items in the list frame");
            Assert.That(items.Append(header).ToArray(), Is.Not.Overlapping, "overlap");
            Assert.That(items.Select(GetText).Append(header.GetComponent<Text>()).ToArray(),
                Is.All.Not.TextOverflowing, "texts");
        }

        private static readonly TestCaseData[] s_dialogLayouts =
        {
            new("Value", "/Path"),
            new TestCaseData(new string('W', 200), "/Path").SetName("{m}(value of 200 characters)"),
            new TestCaseData(string.Join("\n", Enumerable.Repeat("Line", 10)), "/Path")
                .SetName("{m}(value of 10 lines)"),
            new TestCaseData("Value", new string('W', 200)).SetName("{m}(path of 200 characters)"),
        };

        [TestCaseSource(nameof(s_dialogLayouts))]
        [Category("Integration")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InputDialogShown_LayoutIsCorrect(string value, string path)
        {
            await StartCaptureAsync(new[] { new StubVerifyStrategy(new VerifyCandidate(path, value)) });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);
            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var panel = await FindAsync(DialogPanelName, reachable: false);
            var title = await FindAsync(DialogTitleName, reachable: false);
            var targetPath = await FindAsync(TargetPathName, reachable: false);
            var inputField = await FindAsync(InputFieldName);
            var cancelButton = await FindAsync(DialogCancelButtonName);
            var okButton = await FindAsync(OkButtonName);
            var elements = new[] { title, targetPath, inputField, cancelButton, okButton };
            Assert.That(panel, Is.WithinScreen, "dialog in the screen");
            Assert.That((Vector2)GetScreenPosition(DialogPanelName),
                Is.EqualTo(new Vector2(Screen.width, Screen.height) / 2).Using(s_withinOnePixel),
                "dialog at the screen center");
            Assert.That(elements, Is.All.WithinContainer((RectTransform)panel.transform), "elements in the dialog");
            Assert.That(elements, Is.Not.Overlapping, "overlap");
            Assert.That(new[] { title, targetPath, GetText(cancelButton).gameObject, GetText(okButton).gameObject },
                Is.All.Not.TextOverflowing, "texts");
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
                     "the text reads \"Verify mode:\" and \"Pick verify object\" on two lines, legible, " +
                     "glyphs render, not clipped by the window; " +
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

        [TestCase(ScreenArea.Center)]
        [TestCase(ScreenArea.NearBottomRightCorner)]
        [Category("Integration")]
        [Category("VisualVerification")]
        [Description("After running this test, verify the screenshots from the following perspectives: " +
                     "The list is at the clicked position (the screen center, or the bottom right corner of the " +
                     "screen), inside the screen; " +
                     "it is drawn in front of the game screen, which is visible without tint or dimming; " +
                     "the header \"Select verify object\" is above the items and distinguishable from them; " +
                     "each of the 3 items is legible (text/background contrast), glyphs render, font size, style, " +
                     "and family are consistent across the items; " +
                     "the tags <b> and </b> appear as literal characters, nothing is bold; " +
                     "no scroll bar; no distortion or unintended clipping")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CandidateListShown_ListIsDisplayedAtClickedPosition(ScreenArea clickedArea)
        {
            CreateGameText("Hello");
            var candidates = new[]
            {
                new VerifyCandidate("/Canvas/Title", "Title: Hello"),
                new VerifyCandidate("/Canvas/Score", "Score: 100"),
                new VerifyCandidate("/Canvas/Hint", "Hint: <b>Tap</b>"),
            };
            await StartCaptureAsync(new[] { new StubVerifyStrategy(candidates) });
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(s_screenAreas[clickedArea]());

            await ScreenshotHelper.TakeScreenshotAsync();
        }

        [Test]
        [Category("Integration")]
        [Category("VisualVerification")]
        [Description("After running this test, verify the screenshots from the following perspectives: " +
                     "The dialog is at the screen center, in front of the game screen and the CapturingWindow; " +
                     "the header \"Enter expected value\" is at the top; " +
                     "the path \"/Canvas/GameText\" is on the second line in a smaller font than the header; " +
                     "the InputField is in the middle and shows <b> and </b> as literal characters, nothing bold; " +
                     "the Cancel and OK buttons are at the bottom; " +
                     "text/background contrast of every text; " +
                     "font family and style are consistent with the CapturingWindow; " +
                     "no distortion or unintended clipping")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InputDialogShown_DialogIsDisplayedAtScreenCenter()
        {
            CreateGameText("Hint: <b>Tap</b>");
            await StartCaptureAsync();
            await ClickAsync(VerifyButtonName);
            await ClickScreenAsync(GamePosition);

            await ScreenshotHelper.TakeScreenshotAsync();
        }
    }
}
