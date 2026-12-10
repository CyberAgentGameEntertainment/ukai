// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

// Test-basis: docs/design/Design/EasyCapture_ja.md

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using Ukai.Components;
using Ukai.Internals;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using Ukai.TestDoubles;
using Ukai.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Ukai.EasyCapture
{
    [TestFixture]
    [FocusGameView]  // Without the focus, the Input System may process the queued input in an editor update
    [Timeout(30000)] // The helpers that wait for EventSystem.Update to assign the module have no time limit
    public class PointerClickCapturerTest
    {
        public enum PointerType
        {
            Mouse,
            Pen,
            Touchscreen,
        }

        public enum AnotherPointer
        {
            SecondTouchOnSameTouchscreen,
            AnotherPointerDevice,
        }

        public enum DiscardCause
        {
            AnotherPointerPressed,
            CaptureStoppedAndRestarted,
            ModuleUnavailableForOneFrame,
            ComponentDisabledAndEnabledAgain,
        }

        public enum InteractableSelectableWithoutButton
        {
            Toggle,
            InputField,
        }

        public enum NonInteractableCause
        {
            SelectableInteractableIsFalse,
            ParentCanvasGroupInteractableIsFalse,
        }

        public enum ReleaseOn
        {
            AnotherClickReceiver,
            NoClickReceiver,
        }

        public enum DownReceiver
        {
            OwnPointerDownHandler,
            FallbackToClickReceiver,
        }

        public enum ReceiverOnScrollView
        {
            Button,
            ClickReceiverWithoutPointerDownHandler,
        }

        public enum SubmitDevice
        {
            Keyboard,
            Gamepad,
        }

        public enum MovementCapturerPresence
        {
            Absent,
            Present,
        }

        private const int FirstTouchId = 1;
        private const int SecondTouchId = 2;

        private const string ReceiverName = "Receiver";

        // Half of it also exceeds the default pixelDragThreshold (10), so MoveByAsync begins the drag on its first step.
        private static readonly Vector2 s_beyondDragThreshold = new(0, 30);
        private static readonly Vector2 s_withinDragThreshold = new(0, 5);
        private static readonly Vector2 s_receiverSize = new(200, 100);

        private InputTestFixture _input = null!;
        private EventSystem? _eventSystem;
        private string _capturePath = null!;
        private ILogHandler _originalLogHandler = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ReplayController.DisposeInstance();
            UkaiCanvas.DisposeInstance();
            _originalLogHandler = Debug.unityLogger.logHandler;
            _input = new InputTestFixture();
            _input.Setup();
        }

        [TearDown]
        public async Task TearDown()
        {
            Debug.unityLogger.logHandler = _originalLogHandler;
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

        private static PointerClickCapturer CreateSystemUnderTest() =>
            new GameObject("PointerClickCapturer").AddComponent<PointerClickCapturer>();

        private async Task<EventSystem> CreateEventSystemAsync(
            UIPointerBehavior pointerBehavior = UIPointerBehavior.SingleMouseOrPenButMultiTouchAndTrack)
        {
            var gameObject = new GameObject("EventSystem");
            _eventSystem = gameObject.AddComponent<EventSystem>();
            gameObject.AddComponent<InputSystemUIInputModule>().pointerBehavior = pointerBehavior;
            await WaitForModuleAsync(_eventSystem);
            return _eventSystem;
        }

        private static async Task WaitForModuleAsync(EventSystem eventSystem)
        {
            while (eventSystem.currentInputModule == null) // EventSystem.Update assigns the module
            {
                await Awaitable.NextFrameAsync();
            }
        }

        private static GameObject CreateCanvas()
        {
            var gameObject = new GameObject("Canvas");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            gameObject.AddComponent<GraphicRaycaster>();
            return gameObject;
        }

        // Positions are offsets in pixels from the screen center: a Screen Space Overlay canvas without a
        // CanvasScaler maps one unit to one pixel.
        private static GameObject CreateRect(GameObject parent, string name, Vector2 offset, Vector2 size)
        {
            var gameObject = new GameObject(name);
            var rectTransform = gameObject.AddComponent<RectTransform>();
            rectTransform.SetParent(parent.transform, false);
            rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.anchoredPosition = offset;
            rectTransform.sizeDelta = size;
            return gameObject;
        }

        private static GameObject CreateImage(GameObject parent, string name, Vector2 offset, Vector2 size)
        {
            var gameObject = CreateRect(parent, name, offset, size);
            gameObject.AddComponent<Image>();
            return gameObject;
        }

        private static Text CreateLabel(GameObject parent)
        {
            var label = CreateRect(parent, "Label", Vector2.zero, Vector2.zero);
            var rectTransform = (RectTransform)label.transform;
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            var text = label.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return text;
        }

        private static Button CreateButton(GameObject parent, string name = ReceiverName, Vector2 offset = default)
        {
            var gameObject = CreateImage(parent, name, offset, s_receiverSize);
            var button = gameObject.AddComponent<Button>();
            CreateLabel(gameObject);
            return button;
        }

        private static GameObject CreateSelectableWithoutButton(GameObject parent,
            InteractableSelectableWithoutButton receiver)
        {
            var gameObject = CreateImage(parent, ReceiverName, Vector2.zero, s_receiverSize);
            if (receiver == InteractableSelectableWithoutButton.Toggle)
            {
                gameObject.AddComponent<Toggle>();
            }
            else
            {
                gameObject.AddComponent<InputField>().textComponent = CreateLabel(gameObject);
            }

            return gameObject;
        }

        private static GameObject CreateClickReceiverWithoutSelectable(GameObject parent)
        {
            var gameObject = CreateImage(parent, ReceiverName, Vector2.zero, s_receiverSize);
            gameObject.AddComponent<FakePointerClickHandler>();
            return gameObject;
        }

        private static ScrollRect CreateScrollView(GameObject parent)
        {
            var scrollView = CreateImage(parent, "ScrollView", Vector2.zero, new Vector2(300, 300));
            var content = CreateRect(scrollView, "Content", Vector2.zero, new Vector2(300, 600));
            var scrollRect = scrollView.AddComponent<ScrollRect>();
            scrollRect.content = (RectTransform)content.transform;
            scrollRect.horizontal = false;
            return scrollRect;
        }

        private static GameObject CreateReceiverOnScrollView(ScrollRect scrollView, ReceiverOnScrollView receiver)
        {
            var content = scrollView.content.gameObject;
            return receiver switch
            {
                ReceiverOnScrollView.Button => CreateButton(content).gameObject,
                _ => CreateClickReceiverWithoutSelectable(content),
            };
        }

        private static GameObject CreateDragReceiverThatIsDownReceiver(GameObject parent, DownReceiver downReceiver)
        {
            var gameObject = CreateImage(parent, ReceiverName, Vector2.zero, s_receiverSize);
            gameObject.AddComponent<FakePointerClickDragHandler>();
            if (downReceiver == DownReceiver.OwnPointerDownHandler)
            {
                gameObject.AddComponent<SpyOnPointerDownHandler>();
            }

            return gameObject;
        }

        private static async Task ArrangeMovementCapturerAsync(MovementCapturerPresence presence)
        {
            if (presence == MovementCapturerPresence.Absent)
            {
                return;
            }

            // Moved while not capturing, so that it holds no MoveAction of its own and captures nothing during the
            // test unless something calls its CapturePosition, as the EventTrigger-based ClickCapturer does.
            var movementCapturer = new GameObject("MovementCapturer").AddComponent<MovementCapturer>();
            await Awaitable.NextFrameAsync(); // Start gets the CaptureController
            movementCapturer.transform.position += Vector3.one;
            await Awaitable.NextFrameAsync();
        }

        private async Task StartCaptureAsync()
        {
            _capturePath = PathHelper.CreateTemporaryFilePath("yaml");
            await CaptureController.Instance.StartCaptureAsync(new Config { FilePath = _capturePath });
        }

        private static async Task StopCaptureAsync()
        {
            await CaptureController.Instance.StopCaptureAsync();
            await NextFramesAsync();
        }

        // The capture start creates an EventSystem without a module when there is none, for the Ukai UI.
        private static async Task DestroyEventSystemCreatedByCaptureAsync()
        {
            Object.Destroy(EventSystem.current.gameObject);
            await Awaitable.NextFrameAsync();
            Assume.That(EventSystem.current, Is.Null);
        }

        // Every captured action except those the capture start writes.
        private async Task<List<ReplayableAction>> StopCaptureAndReadActionsAsync()
        {
            await CaptureController.Instance.StopCaptureAsync();
            using var reader = new YamlReader(new Config { FilePath = _capturePath, ReadForwardQueueSize = 1000 });
            reader.ReadForward();
            return reader.ReadForwardQueue.Where(x => x is not (InitializeAction or VerifyActiveSceneAction)).ToList();
        }

        private async Task<List<ClickAction>> StopCaptureAndReadClickActionsAsync() =>
            (await StopCaptureAndReadActionsAsync()).OfType<ClickAction>().ToList();

        // Queued input is processed in the input update of the next frame, which runs before Update; the second
        // frame makes sure the frame that processes it has run its Update and the EventSystem.
        private static async Task NextFramesAsync()
        {
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
        }

        private static Vector2 PositionOf(GameObject gameObject) =>
            RectTransformUtility.WorldToScreenPoint(null, gameObject.transform.position);

        private static InputDevice AddDevice(PointerType pointerType) => pointerType switch
        {
            PointerType.Mouse => InputSystem.AddDevice<Mouse>(),
            PointerType.Pen => InputSystem.AddDevice<Pen>(),
            _ => InputSystem.AddDevice<Touchscreen>(),
        };

        private void QueuePointer(InputDevice device, int touchId, Vector2 position, TouchPhase phase)
        {
            var pressed = phase != TouchPhase.Ended;
            switch (device)
            {
                case Mouse mouse:
                    InputSystem.QueueStateEvent(mouse,
                        new MouseState { position = position }.WithButton(MouseButton.Left, pressed));
                    break;
                case Pen pen:
                    InputSystem.QueueStateEvent(pen, new PenState { position = position }.WithButton(PenButton.Tip,
                        pressed));
                    break;
                case Touchscreen touchscreen:
                    _input.SetTouch(touchId, phase, position, queueEventOnly: true, screen: touchscreen);
                    break;
            }
        }

        private void QueuePress(InputDevice device, Vector2 position, int touchId = FirstTouchId) =>
            QueuePointer(device, touchId, position, TouchPhase.Began);

        private void QueueRelease(InputDevice device, Vector2 position, int touchId = FirstTouchId) =>
            QueuePointer(device, touchId, position, TouchPhase.Ended);

        // The input arrived at the device, so that a test expecting nothing captured cannot pass on input
        // that never reached the input system.
        private static void AssumePressed(InputDevice device) =>
            Assume.That(((Pointer)device).press.isPressed, Is.True);

        private async Task PressAsync(InputDevice device, Vector2 position, int touchId = FirstTouchId)
        {
            QueuePress(device, position, touchId);
            await NextFramesAsync();
            AssumePressed(device);
        }

        private async Task MoveAsync(InputDevice device, Vector2 position, int touchId = FirstTouchId)
        {
            QueuePointer(device, touchId, position, TouchPhase.Moved);
            await NextFramesAsync();
        }

        private async Task ReleaseAsync(InputDevice device, Vector2 position, int touchId = FirstTouchId)
        {
            QueueRelease(device, position, touchId);
            await NextFramesAsync();
        }

        private async Task ClickAsync(InputDevice device, Vector2 position)
        {
            await PressAsync(device, position);
            await ReleaseAsync(device, position);
        }

        // Moves in two steps: uGUI begins a drag at the first move beyond the threshold, and drags the
        // ScrollRect only by the moves after it.
        private async Task MoveByAsync(InputDevice device, Vector2 position, Vector2 delta)
        {
            await MoveAsync(device, position + delta / 2);
            await MoveAsync(device, position + delta);
        }

        private async Task DragAsync(InputDevice device, Vector2 position, Vector2 delta)
        {
            await PressAsync(device, position);
            await MoveByAsync(device, position, delta);
            await ReleaseAsync(device, position + delta);
        }

        private async Task PressAndReleaseInSameFrameAsync(InputDevice device, Vector2 position)
        {
            QueuePress(device, position);
            QueueRelease(device, position);
            await NextFramesAsync();
        }

        private async Task DiscardStateAsync(DiscardCause discardCause, PointerClickCapturer sut, Mouse mouse,
            Vector2 position)
        {
            await PressAsync(mouse, position);
            switch (discardCause)
            {
                case DiscardCause.AnotherPointerPressed:
                    var pen = InputSystem.AddDevice<Pen>();
                    await PressAsync(pen, position);
                    await ReleaseAsync(pen, position);
                    break;
                case DiscardCause.CaptureStoppedAndRestarted:
                    await StopCaptureAsync();
                    await StartCaptureAsync();
                    break;
                case DiscardCause.ModuleUnavailableForOneFrame:
                    await MakeModuleUnavailableForOneFrameAsync();
                    break;
                case DiscardCause.ComponentDisabledAndEnabledAgain:
                    await DisableAndEnableAsync(sut);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(discardCause), discardCause, null);
            }

            await ReleaseAsync(mouse, position);
        }

        private async Task MakeModuleUnavailableForOneFrameAsync()
        {
            _eventSystem!.enabled = false; // EventSystem.current is null while no EventSystem is enabled
            await Awaitable.NextFrameAsync();
            _eventSystem.enabled = true;
            await WaitForModuleAsync(_eventSystem);
            await NextFramesAsync();
        }

        private static async Task DisableAndEnableAsync(PointerClickCapturer sut)
        {
            sut.enabled = false;
            await Awaitable.NextFrameAsync();
            sut.enabled = true;
            await NextFramesAsync();
        }

        private static bool IsAnotherPointerWarning((LogType LogType, Object? Context, string Message) log) =>
            log.LogType == LogType.Warning && log.Message.Contains("Another pointer");

        private static bool IsClickActionOfButton(ReplayableAction action) =>
            action is ClickAction { ClickTarget: ReplayableButton { Name: ReceiverName } };

        private static bool IsClickActionOfGameObject(ReplayableAction action) =>
            action is ClickAction { ClickTarget: ReplayableObject { Name: ReceiverName } };

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnButtonBeforeCaptureStarts_ReleaseDuringCaptureCapturesNothing()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await PressAsync(mouse, PositionOf(button.gameObject));

            await StartCaptureAsync();
            await ReleaseAsync(mouse, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnButtonWhenCaptureStopsAndRestarts_ReleaseCapturesNothing()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, PositionOf(button.gameObject));

            await StopCaptureAsync();
            await StartCaptureAsync();
            await ReleaseAsync(mouse, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        private static (InputDevice First, InputDevice Another, int AnotherTouchId) AddPointers(
            AnotherPointer anotherPointer)
        {
            if (anotherPointer == AnotherPointer.SecondTouchOnSameTouchscreen)
            {
                var touchscreen = InputSystem.AddDevice<Touchscreen>();
                return (touchscreen, touchscreen, SecondTouchId);
            }

            return (InputSystem.AddDevice<Mouse>(), InputSystem.AddDevice<Pen>(), FirstTouchId);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task AnotherPointerPressedWhilePressedOnButton_ReleaseOfFirstPointerCapturesNothing(
            [Values] AnotherPointer anotherPointer)
        {
            await CreateEventSystemAsync(UIPointerBehavior.SingleUnifiedPointer);
            var button = CreateButton(CreateCanvas());
            var position = PositionOf(button.gameObject);
            var (first, another, anotherTouchId) = AddPointers(anotherPointer);
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(first, position);

            await PressAsync(another, position, anotherTouchId);
            await ReleaseAsync(first, position);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task AnotherPointerPressedAndReleasedOnButtonWhileFirstIsPressed_SecondPointerClickCapturesNothing(
            [Values] AnotherPointer anotherPointer)
        {
            await CreateEventSystemAsync(UIPointerBehavior.SingleUnifiedPointer);
            var button = CreateButton(CreateCanvas());
            var position = PositionOf(button.gameObject);
            var (first, another, anotherTouchId) = AddPointers(anotherPointer);
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(first, position);

            await PressAsync(another, position, anotherTouchId);
            await ReleaseAsync(another, position, anotherTouchId);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnButtonWhenModuleBecomesUnavailableAndAvailableAgain_ReleaseCapturesNothing()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, PositionOf(button.gameObject));

            await MakeModuleUnavailableForOneFrameAsync();
            await ReleaseAsync(mouse, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task StateDiscardedAndAllPointersReleased_NextClickOnButtonCapturesClickActionOfButton(
            [Values] DiscardCause discardCause)
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var position = PositionOf(button.gameObject);
            var mouse = InputSystem.AddDevice<Mouse>();
            var sut = CreateSystemUnderTest();
            await StartCaptureAsync();
            await DiscardStateAsync(discardCause, sut, mouse, position);

            await ClickAsync(mouse, position);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CancelledByDragThenMovedBackWithinThreshold_ReleaseCapturesNothing()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateScrollView(CreateCanvas()).content.gameObject);
            var position = PositionOf(button.gameObject);
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, position);
            await MoveByAsync(mouse, position, s_beyondDragThreshold);

            await MoveAsync(mouse, position);
            await ReleaseAsync(mouse, position);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnButtonWhenComponentIsDisabledAndEnabledAgain_ReleaseCapturesNothing()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            var sut = CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, PositionOf(button.gameObject));

            await DisableAndEnableAsync(sut);
            await ReleaseAsync(mouse, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnButton_CapturesClickActionOfButton([Values] PointerType pointer)
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await ClickAsync(device, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnInteractableSelectableWithoutButton_CapturesClickActionOfGameObject(
            [Values] InteractableSelectableWithoutButton receiver)
        {
            await CreateEventSystemAsync();
            var gameObject = CreateSelectableWithoutButton(CreateCanvas(), receiver);
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await ClickAsync(mouse, PositionOf(gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfGameObject));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnClickReceiverWithoutSelectable_CapturesClickActionOfGameObject()
        {
            await CreateEventSystemAsync();
            var gameObject = CreateClickReceiverWithoutSelectable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await ClickAsync(mouse, PositionOf(gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfGameObject));
        }

        private static Button CreateNonInteractableButton(NonInteractableCause cause)
        {
            var canvas = CreateCanvas();
            var button = CreateButton(canvas);
            if (cause == NonInteractableCause.SelectableInteractableIsFalse)
            {
                button.interactable = false;
            }
            else
            {
                canvas.AddComponent<CanvasGroup>().interactable = false;
            }

            return button;
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnNonInteractableSelectable_CapturesNothing([Values] NonInteractableCause cause)
        {
            await CreateEventSystemAsync();
            var button = CreateNonInteractableButton(cause);
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await ClickAsync(mouse, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        private static GameObject CreateReleaseTarget(GameObject canvas, ReleaseOn releaseOn)
        {
            var offset = new Vector2(0, s_receiverSize.y + 20);
            return releaseOn switch
            {
                ReleaseOn.AnotherClickReceiver => CreateButton(canvas, "AnotherReceiver", offset).gameObject,
                _ => CreateImage(canvas, "NoClickReceiver", offset, s_receiverSize),
            };
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressOnClickReceiverAndReleaseOnAnotherPlace_CapturesNothing([Values] ReleaseOn releaseOn)
        {
            await CreateEventSystemAsync();
            var canvas = CreateCanvas();
            var button = CreateButton(canvas);
            var releaseTarget = CreateReleaseTarget(canvas, releaseOn);
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await PressAsync(mouse, PositionOf(button.gameObject));
            await MoveAsync(mouse, PositionOf(releaseTarget));
            await ReleaseAsync(mouse, PositionOf(releaseTarget));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickWhereNoClickReceiver_CapturesNothing()
        {
            await CreateEventSystemAsync();
            var image = CreateImage(CreateCanvas(), "NoClickReceiver", Vector2.zero, s_receiverSize);
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await ClickAsync(mouse, PositionOf(image));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DragBeyondThresholdOnButtonWithoutDragReceiver_CapturesClickActionOfButton()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DragAsync(mouse, PositionOf(button.gameObject), s_beyondDragThreshold);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DragWithinThresholdOnButtonOnScrollView_CapturesClickActionOfButton()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateScrollView(CreateCanvas()).content.gameObject);
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DragAsync(mouse, PositionOf(button.gameObject), s_withinDragThreshold);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DragBeyondThresholdWhereDragReceiverIsDownReceiver_CapturesClickActionOfGameObject(
            [Values] DownReceiver downReceiver)
        {
            await CreateEventSystemAsync();
            var gameObject = CreateDragReceiverThatIsDownReceiver(CreateCanvas(), downReceiver);
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DragAsync(mouse, PositionOf(gameObject), s_beyondDragThreshold);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfGameObject));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DragBeyondThresholdWhereDragReceiverDiffersFromDownReceiver_CapturesNothing(
            [Values] ReceiverOnScrollView receiver)
        {
            await CreateEventSystemAsync();
            var gameObject = CreateReceiverOnScrollView(CreateScrollView(CreateCanvas()), receiver);
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DragAsync(mouse, PositionOf(gameObject), s_beyondDragThreshold);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task MovedBeyondThresholdInReleaseFrameOnButtonOnScrollView_CapturesClickActionOfButton()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateScrollView(CreateCanvas()).content.gameObject);
            var position = PositionOf(button.gameObject);
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, position);

            await ReleaseAsync(mouse, position + s_beyondDragThreshold);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SecondTouchClickedOnButtonWhileFirstTouchIsHeld_CapturesClickActionOfEachTouch()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var position = PositionOf(button.gameObject);
            var touchscreen = InputSystem.AddDevice<Touchscreen>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(touchscreen, position);

            await PressAsync(touchscreen, position, SecondTouchId);
            await ReleaseAsync(touchscreen, position, SecondTouchId);
            await ReleaseAsync(touchscreen, position);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(2).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PenPressedWhileMousePressedOnButton_ReleaseOfMouseCapturesNothing()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var position = PositionOf(button.gameObject);
            var mouse = InputSystem.AddDevice<Mouse>();
            var pen = InputSystem.AddDevice<Pen>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, position);

            await PressAsync(pen, position);
            await ReleaseAsync(mouse, position);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task AnotherPointerPressedWhilePressedOnButton_LogsWarningOnce(
            [Values] AnotherPointer anotherPointer)
        {
            await CreateEventSystemAsync(UIPointerBehavior.SingleUnifiedPointer);
            var button = CreateButton(CreateCanvas());
            var position = PositionOf(button.gameObject);
            var (first, another, anotherTouchId) = AddPointers(anotherPointer);
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(first, position);
            var spyLogHandler = new SpyLogHandler();
            Debug.unityLogger.logHandler = spyLogHandler;

            await PressAsync(another, position, anotherTouchId);

            Assert.That(spyLogHandler.Logs.Count(IsAnotherPointerWarning), Is.EqualTo(1));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CaptureStoppedWhilePressedOnButton_DoesNotLogAnotherPointerWarning()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, PositionOf(button.gameObject));
            var spyLogHandler = new SpyLogHandler();
            Debug.unityLogger.logHandler = spyLogHandler;

            await StopCaptureAsync();
            await NextFramesAsync();

            Assert.That(spyLogHandler.Logs.Count(IsAnotherPointerWarning), Is.EqualTo(0));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public void UpdateModeIsNotDynamicUpdate_LogsWarningOnAwake()
        {
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsInFixedUpdate;
            var spyLogHandler = new SpyLogHandler();
            Debug.unityLogger.logHandler = spyLogHandler;

            var sut = CreateSystemUnderTest();

            Assert.That(spyLogHandler.Logs, Has.Some.Matches<(LogType LogType, Object? Context, string Message)>(x =>
                x.LogType == LogType.Warning && x.Context == sut &&
                x.Message.Contains(nameof(InputSettings.UpdateMode.ProcessEventsInFixedUpdate))));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NoInputSystemUIInputModuleAvailable_CapturesNothing()
        {
            var button = CreateButton(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await DestroyEventSystemCreatedByCaptureAsync();

            await ClickAsync(mouse, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        private static ButtonControl GetSubmitButton(SubmitDevice device) => device switch
        {
            SubmitDevice.Keyboard => InputSystem.AddDevice<Keyboard>().enterKey,
            _ => InputSystem.AddDevice<Gamepad>().buttonSouth,
        };

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SubmitOnSelectedButton_CapturesNothing([Values] SubmitDevice device)
        {
            var eventSystem = await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var spyButton = button.gameObject.AddComponent<SpyButton>();
            var submitButton = GetSubmitButton(device);
            CreateSystemUnderTest();
            await StartCaptureAsync();
            eventSystem.SetSelectedGameObject(button.gameObject);

            _input.Press(submitButton, queueEventOnly: true);
            await NextFramesAsync();
            _input.Release(submitButton, queueEventOnly: true);
            await NextFramesAsync();

            Assume.That(spyButton.ClickCount, Is.EqualTo(1));
            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressAndReleaseInSameFrameOnButton_CapturesClickActionOfButton()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await PressAndReleaseInSameFrameAsync(mouse, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        private static async Task AssumeTopmostHitIsAsync(EventSystem eventSystem, GameObject expected)
        {
            await Awaitable.NextFrameAsync(); // Graphics are not raycastable until their canvas is rendered
            var hits = new List<RaycastResult>();
            eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = PositionOf(expected) }, hits);
            Assume.That(hits.Select(x => x.gameObject).FirstOrDefault(), Is.EqualTo(expected));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnChildOfClickReceiver_CapturesClickActionOfClickReceiver()
        {
            var eventSystem = await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var label = button.GetComponentInChildren<Text>().gameObject;
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await AssumeTopmostHitIsAsync(eventSystem, label);
            await StartCaptureAsync();

            await ClickAsync(mouse, PositionOf(label));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ReleaseAtPositionOtherThanPressOnSameReceiver_CapturesReleasePositionAsClickPosition()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var pressPosition = PositionOf(button.gameObject);
            var releasePosition = pressPosition + s_beyondDragThreshold;
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await PressAsync(mouse, pressPosition);
            await MoveAsync(mouse, releasePosition);
            await ReleaseAsync(mouse, releasePosition);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual.Select(x => x.ClickPosition), Is.EqualTo(new[] { releasePosition }));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickWhileNotCapturing_CapturesNothing()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();

            await ClickAsync(mouse, PositionOf(button.gameObject));

            await StartCaptureAsync();
            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnUkaiUI_CapturesNothing()
        {
            var eventSystem = await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var ukaiUi = CreateImage(UkaiCanvas.GetInstance(1).CanvasRoot!, "UkaiUi", Vector2.zero, s_receiverSize);
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await AssumeTopmostHitIsAsync(eventSystem, ukaiUi);
            await StartCaptureAsync();

            await ClickAsync(mouse, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnButton_CapturesClickActionBeforeOnClick()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            button.onClick.AddListener(() => button.name = "RenamedByOnClick");
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await ClickAsync(mouse, PositionOf(button.gameObject));

            Assume.That(button.name, Is.EqualTo("RenamedByOnClick"));
            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnButton_InvokesOnClickOnce()
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var spyButton = button.gameObject.AddComponent<SpyButton>();
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await ClickAsync(mouse, PositionOf(button.gameObject));

            Assert.That(spyButton.ClickCount, Is.EqualTo(1));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DragBeyondThresholdOnButtonOnScrollView_ScrollsScrollView()
        {
            await CreateEventSystemAsync();
            var scrollView = CreateScrollView(CreateCanvas());
            var button = CreateButton(scrollView.content.gameObject);
            var contentPosition = scrollView.content.anchoredPosition;
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await PressAsync(mouse, PositionOf(button.gameObject));
            await MoveByAsync(mouse, PositionOf(button.gameObject), s_beyondDragThreshold);

            Assert.That(scrollView.content.anchoredPosition, Is.Not.EqualTo(contentPosition));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnButton_InputsOtherThanClickReceiverDoNotAffectCapturedActions(
            [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await ClickAsync(mouse, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            ClickOnInteractableSelectableWithoutButton_InputsOtherThanClickReceiverDoNotAffectCapturedActions(
                [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var toggle = CreateSelectableWithoutButton(CreateCanvas(), InteractableSelectableWithoutButton.Toggle);
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await ClickAsync(device, PositionOf(toggle));

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfGameObject));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnClickReceiverWithoutSelectable_InputsOtherThanClickReceiverDoNotAffectCapturedActions(
            [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var gameObject = CreateClickReceiverWithoutSelectable(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await ClickAsync(device, PositionOf(gameObject));

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfGameObject));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnNonInteractableSelectable_InputsOtherThanInteractableDoNotAffectCapturedActions(
            [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var button = CreateNonInteractableButton(NonInteractableCause.SelectableInteractableIsFalse);
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await ClickAsync(device, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            PressOnClickReceiverAndReleaseOnAnotherPlace_InputsOtherThanReceiversDoNotAffectCapturedActions(
                [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var canvas = CreateCanvas();
            var button = CreateButton(canvas);
            var releaseTarget = CreateReleaseTarget(canvas, ReleaseOn.AnotherClickReceiver);
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await PressAsync(device, PositionOf(button.gameObject));
            await MoveAsync(device, PositionOf(releaseTarget));
            await ReleaseAsync(device, PositionOf(releaseTarget));

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickWhereNoClickReceiver_InputsOtherThanClickReceiverDoNotAffectCapturedActions(
            [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var image = CreateImage(CreateCanvas(), "NoClickReceiver", Vector2.zero, s_receiverSize);
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await ClickAsync(device, PositionOf(image));

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DragBeyondThresholdOnButtonWithoutDragReceiver_InputsOtherThanDragDoNotAffectCapturedActions(
            [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await DragAsync(device, PositionOf(button.gameObject), s_beyondDragThreshold);

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DragWithinThresholdOnButtonOnScrollView_InputsOtherThanDragDoNotAffectCapturedActions(
            [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateScrollView(CreateCanvas()).content.gameObject);
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await DragAsync(device, PositionOf(button.gameObject), s_withinDragThreshold);

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            DragBeyondThresholdWhereDragReceiverIsDownReceiver_InputsOtherThanDragDoNotAffectCapturedActions(
                [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var gameObject = CreateDragReceiverThatIsDownReceiver(CreateCanvas(), DownReceiver.OwnPointerDownHandler);
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await DragAsync(device, PositionOf(gameObject), s_beyondDragThreshold);

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfGameObject));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            DragBeyondThresholdWhereDragReceiverDiffersFromDownReceiver_InputsOtherThanDragDoNotAffectCapturedActions(
                [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var button = CreateReceiverOnScrollView(CreateScrollView(CreateCanvas()), ReceiverOnScrollView.Button);
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await DragAsync(device, PositionOf(button), s_beyondDragThreshold);

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NoInputSystemUIInputModuleAvailable_InputsOtherThanModuleDoNotAffectCapturedActions(
            [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            var button = CreateButton(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();
            await DestroyEventSystemCreatedByCaptureAsync();

            await ClickAsync(device, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressAndReleaseInSameFrameOnButton_InputsOtherThanTimingDoNotAffectCapturedActions(
            [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await PressAndReleaseInSameFrameAsync(device, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnChildOfClickReceiver_InputsOtherThanHitObjectDoNotAffectCapturedActions(
            [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            var eventSystem = await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var label = button.GetComponentInChildren<Text>().gameObject;
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await AssumeTopmostHitIsAsync(eventSystem, label);
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await ClickAsync(device, PositionOf(label));

            var actual = await StopCaptureAndReadActionsAsync();
            Assert.That(actual, Has.Count.EqualTo(1).And.All.Matches<ReplayableAction>(IsClickActionOfButton));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            ReleaseAtPositionOtherThanPressOnSameReceiver_InputsOtherThanReleasePositionDoNotAffectClickPosition(
                [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var pressPosition = PositionOf(button.gameObject);
            var releasePosition = pressPosition + s_beyondDragThreshold;
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await PressAsync(device, pressPosition);
            await MoveAsync(device, releasePosition);
            await ReleaseAsync(device, releasePosition);

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual.Select(x => x.ClickPosition), Is.EqualTo(new[] { releasePosition }));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickWhileNotCapturing_InputsOtherThanIsCapturingDoNotAffectCapturedActions(
            [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await ArrangeMovementCapturerAsync(movementCapturer);

            await ClickAsync(device, PositionOf(button.gameObject));

            await StartCaptureAsync();
            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOnUkaiUI_InputsOtherThanHitObjectDoNotAffectCapturedActions(
            [Values] PointerType pointer, [Values] MovementCapturerPresence movementCapturer)
        {
            var eventSystem = await CreateEventSystemAsync();
            var button = CreateButton(CreateCanvas());
            var ukaiUi = CreateImage(UkaiCanvas.GetInstance(1).CanvasRoot!, "UkaiUi", Vector2.zero, s_receiverSize);
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await AssumeTopmostHitIsAsync(eventSystem, ukaiUi);
            await ArrangeMovementCapturerAsync(movementCapturer);
            await StartCaptureAsync();

            await ClickAsync(device, PositionOf(button.gameObject));

            var actual = await StopCaptureAndReadClickActionsAsync();
            Assert.That(actual, Is.Empty);
        }
    }
}
