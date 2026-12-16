// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: https://github.com/SGE-CoreTech/UkaiWorkspace/issues/45
// Test-basis: GLOSSARY.md

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using Ukai.Internals;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using Ukai.UI;
using Ukai.VerifyStrategies;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// The namespace is that of the class under test, as in the other tests of this directory; Rider derives another
// one from the path, because this package is embedded as a git submodule.
// ReSharper disable once CheckNamespace
namespace Ukai.EasyCapture
{
    // The test cases of the object picking mode that need a ClickAction captured by the PointerClickCapturer,
    // which watches the pointer devices of the Input System. The others are in Ukai.UI.VerifyTargetPickingModeTest.
    [TestFixture]
    [FocusGameView]  // Without the focus, the Input System may process the queued input in an editor update
    [Timeout(30000)] // The helper that waits for EventSystem.Update to assign the module has no time limit
    public class VerifyTargetPickingModeTest
    {
        public enum ClickedObject
        {
            GameButtonBehindTransparentImage,
            CandidateInList,
            OutsideCandidateListFrame,
            InputFieldOfInputDialog,
            CancelButtonOfInputDialog,
            OkButtonOfInputDialog,
        }

        private const string VerifyButtonName = "VerifyButton";
        private const string CancelButtonName = "CancelButton";
        private const string GameButtonName = "GameButton";
        private const string FirstCandidateName = "Candidate (0)";

        // The GameObjects of the Ukai UI to click in order after the click on the game Button, which shows the
        // candidate list; the last one is the clicked object of the test case.
        private static readonly Dictionary<ClickedObject, string[]> s_clicksAfterGameButton = new()
        {
            { ClickedObject.GameButtonBehindTransparentImage, Array.Empty<string>() },
            { ClickedObject.CandidateInList, new[] { FirstCandidateName } },
            { ClickedObject.OutsideCandidateListFrame, new[] { "CandidateListOutside" } },
            { ClickedObject.InputFieldOfInputDialog, new[] { FirstCandidateName, "ExpectedInputField" } },
            { ClickedObject.CancelButtonOfInputDialog, new[] { FirstCandidateName, "ExpectedCancelButton" } },
            { ClickedObject.OkButtonOfInputDialog, new[] { FirstCandidateName, "ExpectedOkButton" } },
        };

        private InputTestFixture _input = null!;
        private EventSystem? _eventSystem;
        private string _capturePath = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ReplayController.DisposeInstance();
            UkaiCanvas.DisposeInstance();
            CapturingWindow.ClearPlayerPrefs();
            _input = new InputTestFixture();
            _input.Setup();
        }

        [TearDown]
        public async Task TearDown()
        {
            await CaptureController.DisposeInstanceAsync();
            UkaiCanvas.DisposeInstance();
            if (_eventSystem != null)
            {
                // Destroyed before restoring the input system, so that the module releases its actions in the
                // input system of the test.
                Object.DestroyImmediate(_eventSystem.gameObject);
            }

            _input.TearDown();
        }

        private async Task CreateEventSystemAsync()
        {
            var gameObject = new GameObject("EventSystem");
            _eventSystem = gameObject.AddComponent<EventSystem>();
            gameObject.AddComponent<InputSystemUIInputModule>();
            while (_eventSystem.currentInputModule == null) // EventSystem.Update assigns the module
            {
                await Awaitable.NextFrameAsync();
            }
        }

        // Below the CapturingWindow.
        private static Vector2 CreateGameButton()
        {
            var canvas = new GameObject("Canvas").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            var rectTransform = new GameObject(GameButtonName).AddComponent<RectTransform>();
            rectTransform.SetParent(canvas.transform, false);
            rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(0.5f, 0.25f);
            rectTransform.sizeDelta = new Vector2(200, 100);
            rectTransform.gameObject.AddComponent<Image>();
            rectTransform.gameObject.AddComponent<Button>();
            return new Vector2(Screen.width / 2f, Screen.height / 4f);
        }

        private async Task StartCaptureAsync()
        {
            _capturePath = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new Config { FilePath = _capturePath, TakeScreenshot = false };
            config.VerifyStrategies.Clear();
            config.VerifyStrategies.Add(new StubVerifyStrategy(new VerifyCandidate(string.Empty, string.Empty),
                new VerifyCandidate(string.Empty, string.Empty)));
            await CaptureController.Instance.StartCaptureAsync(config);
        }

        // Every captured action, including those the capture start writes.
        private async Task<List<ReplayableAction>> StopCaptureAndReadActionsAsync()
        {
            await CaptureController.Instance.StopCaptureAsync();
            using var reader = new YamlReader(new Config { FilePath = _capturePath, ReadForwardQueueSize = 1000 });
            reader.ReadForward();
            return new List<ReplayableAction>(reader.ReadForwardQueue);
        }

        // Queued input is processed in the input update of the next frame, which runs before Update; the second
        // frame makes sure the frame that processes it has run its Update and the EventSystem.
        private static async Task NextFramesAsync()
        {
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
        }

        private static async Task ClickAsync(Mouse mouse, Vector2 position)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
            await NextFramesAsync();
            // The input arrived at the device, so that a test expecting nothing captured cannot pass on input
            // that never reached the input system.
            Assume.That(mouse.press.isPressed, Is.True);
            InputSystem.QueueStateEvent(mouse,
                new MouseState { position = position }.WithButton(MouseButton.Left, false));
            await NextFramesAsync();
        }

        private static async Task ClickAsync(Mouse mouse, string name)
        {
            var result = await new GameObjectFinder().FindByNameAsync(name, interactable: true);
            await ClickAsync(mouse, result.RaycastResult.screenPosition);
        }

        private static async Task ClickEachAsync(Mouse mouse, IEnumerable<string> names)
        {
            foreach (var name in names)
            {
                await ClickAsync(mouse, name);
            }
        }

        [TestCase(ClickedObject.GameButtonBehindTransparentImage)]
        [TestCase(ClickedObject.CandidateInList)]
        [TestCase(ClickedObject.OutsideCandidateListFrame)]
        [TestCase(ClickedObject.InputFieldOfInputDialog)]
        [TestCase(ClickedObject.CancelButtonOfInputDialog)]
        [TestCase(ClickedObject.OkButtonOfInputDialog)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickInPickingMode_ClickActionIsNotCaptured(ClickedObject clickedObject)
        {
            await CreateEventSystemAsync();
            var gameButtonPosition = CreateGameButton();
            var mouse = InputSystem.AddDevice<Mouse>();
            new GameObject("PointerClickCapturer").AddComponent<PointerClickCapturer>();
            await StartCaptureAsync();
            await ClickAsync(mouse, VerifyButtonName);
            await new GameObjectFinder().FindByNameAsync(CancelButtonName); // In the object picking mode

            await ClickAsync(mouse, gameButtonPosition);
            await ClickEachAsync(mouse, s_clicksAfterGameButton[clickedObject]);

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Has.None.InstanceOf<ClickAction>());
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CancelAfterTimeElapsedInPickingMode_NextActionDelayIncludesElapsedTime()
        {
            await CreateEventSystemAsync();
            var gameButtonPosition = CreateGameButton();
            var mouse = InputSystem.AddDevice<Mouse>();
            new GameObject("PointerClickCapturer").AddComponent<PointerClickCapturer>();
            await StartCaptureAsync();
            await ClickAsync(mouse, VerifyButtonName);
            // The elapsed time is the input under test, so there is no transition to wait for; in real time, as
            // the timestamps of the actions are.
#pragma warning disable UTF4004
            await Task.Delay(TimeSpan.FromSeconds(1));
#pragma warning restore UTF4004

            await ClickAsync(mouse, CancelButtonName);
            await ClickAsync(mouse, gameButtonPosition);

            var actions = await StopCaptureAndReadActionsAsync();
            Assume.That(actions[^1], Is.InstanceOf<ClickAction>());
            Assert.That(actions[^1].UnscaledTime - actions[^2].UnscaledTime, Is.GreaterThanOrEqualTo(1f));
        }
    }
}
