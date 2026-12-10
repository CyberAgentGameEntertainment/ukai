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
using Ukai.Internals;
using Ukai.ReplayableActions;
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

namespace Ukai.Components.EasyCapture
{
    [TestFixture]
    [FocusGameView]  // Without the focus, the Input System may process the queued input in an editor update
    [Timeout(30000)] // The helpers that wait for EventSystem.Update to assign the module have no time limit
    public class PointerDragCapturerTest
    {
        public enum PointerType
        {
            Mouse,
            Pen,
            Touchscreen,
        }

        public enum Deactivation
        {
            Disable,
            Destroy,
        }

        public enum PressState
        {
            Idle,
            Pressed,
        }

        public enum Occurrence
        {
            SecondPointerPressed,
            CaptureStopped,
            EventSystemUnavailable,
            CapturerDisabled,
            CapturerDestroyed,
        }

        public enum SubmitDevice
        {
            Keyboard,
            Gamepad,
        }

        private const int FirstTouchId = 1;
        private const int SecondTouchId = 2;

        private const string DraggableName = "Draggable";

        // With the default pixelDragThreshold (10): 5 px below it, then 20 px beyond it.
        private static readonly Vector2 s_pressPosition = new(100, 100);
        private static readonly Vector2 s_belowThresholdPosition = new(105, 100);
        private static readonly Vector2 s_beyondThresholdPosition = new(120, 100);
        private static readonly Vector2 s_endPosition = new(200, 150);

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

        private static PointerDragCapturer CreateSystemUnderTest() =>
            new GameObject("PointerDragCapturer").AddComponent<PointerDragCapturer>();

        private async Task<EventSystem> CreateEventSystemAsync(
            UIPointerBehavior pointerBehavior = UIPointerBehavior.SingleMouseOrPenButMultiTouchAndTrack)
        {
            var gameObject = new GameObject("EventSystem");
            _eventSystem = gameObject.AddComponent<EventSystem>();
            _eventSystem.pixelDragThreshold = 10;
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

        // Stretched over its parent, so that every position the tests use hits it whatever the Game View size.
        private static GameObject CreateStretchedImage(GameObject parent, string name)
        {
            var gameObject = new GameObject(name);
            var rectTransform = gameObject.AddComponent<RectTransform>();
            rectTransform.SetParent(parent.transform, false);
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.sizeDelta = Vector2.zero;
            gameObject.AddComponent<Image>();
            return gameObject;
        }

        private static GameObject CreateDraggable(GameObject parent)
        {
            var gameObject = CreateStretchedImage(parent, DraggableName);
            gameObject.AddComponent<FakeDragHandler>();
            return gameObject;
        }

        private static void CreateNonDraggable(GameObject parent) =>
            CreateStretchedImage(parent, "NonDraggable");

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

        // The DragActions of the last capture, stopping it if it is still running.
        private async Task<List<DragAction>> ReadDragActionsAsync()
        {
            if (CaptureController.Instance.IsCapturing)
            {
                await CaptureController.Instance.StopCaptureAsync();
            }

            using var reader = new YamlReader(new Config { FilePath = _capturePath, ReadForwardQueueSize = 1000 });
            reader.ReadForward();
            return reader.ReadForwardQueue.OfType<DragAction>().ToList();
        }

        private static List<DragAction> InPhase(IEnumerable<DragAction> actions, ParallelActionPhase phase) =>
            actions.Where(x => x.ActionPhase == phase).ToList();

        // Queued input is processed in the input update of the next frame, which runs before Update; the second
        // frame makes sure the frame that processes it has run its Update and the EventSystem.
        private static async Task NextFramesAsync()
        {
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
        }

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

        // The input arrived at the device, so that a test expecting nothing captured cannot pass on input
        // that never reached the input system.
        private static void AssumePressed(InputDevice device) =>
            Assume.That(((Pointer)device).press.isPressed, Is.True);

        private async Task PressAsync(InputDevice device, Vector2 position, int touchId = FirstTouchId)
        {
            QueuePointer(device, touchId, position, TouchPhase.Began);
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
            QueuePointer(device, touchId, position, TouchPhase.Ended);
            await NextFramesAsync();
        }

        // Moves beyond the threshold, then further, as the drag the test design gives.
        private async Task MoveBeyondThresholdAsync(InputDevice device, int touchId = FirstTouchId)
        {
            await MoveAsync(device, s_beyondThresholdPosition, touchId);
            await MoveAsync(device, s_endPosition, touchId);
        }

        private async Task StartDragAsync(InputDevice device)
        {
            await PressAsync(device, s_pressPosition);
            await MoveAsync(device, s_beyondThresholdPosition);
        }

        private async Task DragAsync(InputDevice device, int touchId = FirstTouchId)
        {
            await PressAsync(device, s_pressPosition, touchId);
            await MoveBeyondThresholdAsync(device, touchId);
            await ReleaseAsync(device, s_endPosition, touchId);
        }

        private async Task DragBelowThresholdAsync(InputDevice device)
        {
            await PressAsync(device, s_pressPosition);
            await MoveAsync(device, s_belowThresholdPosition);
            await ReleaseAsync(device, s_belowThresholdPosition);
        }

        // Discards the state by a second touch pressed while the first touch is held.
        private async Task DiscardStateAsync(Touchscreen touchscreen)
        {
            await PressAsync(touchscreen, s_pressPosition);
            await PressAsync(touchscreen, s_pressPosition, SecondTouchId);
        }

        private async Task MakeModuleUnavailableForOneFrameAsync()
        {
            _eventSystem!.enabled = false; // EventSystem.current is null while no EventSystem is enabled
            await Awaitable.NextFrameAsync();
            _eventSystem.enabled = true;
            await WaitForModuleAsync(_eventSystem);
            await NextFramesAsync();
        }

        private static async Task DeactivateAsync(PointerDragCapturer sut, Deactivation deactivation)
        {
            if (deactivation == Deactivation.Disable)
            {
                sut.enabled = false;
            }
            else
            {
                Object.Destroy(sut.gameObject);
            }

            await NextFramesAsync();
        }

        private static async Task DisableAndEnableAsync(PointerDragCapturer sut)
        {
            sut.enabled = false;
            await Awaitable.NextFrameAsync();
            sut.enabled = true;
            await NextFramesAsync();
        }

        private async Task OccurAsync(Occurrence occurrence, PointerDragCapturer sut, Touchscreen touchscreen)
        {
            switch (occurrence)
            {
                case Occurrence.SecondPointerPressed:
                    await PressAsync(touchscreen, s_pressPosition, SecondTouchId);
                    break;
                case Occurrence.CaptureStopped:
                    await StopCaptureAsync();
                    break;
                case Occurrence.EventSystemUnavailable:
                    await MakeModuleUnavailableForOneFrameAsync();
                    break;
                case Occurrence.CapturerDisabled:
                    await DeactivateAsync(sut, Deactivation.Disable);
                    break;
                case Occurrence.CapturerDestroyed:
                    await DeactivateAsync(sut, Deactivation.Destroy);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(occurrence), occurrence, null);
            }
        }

        private static async Task AssumeTopmostHitIsAsync(EventSystem eventSystem, GameObject expected)
        {
            await Awaitable.NextFrameAsync(); // Graphics are not raycastable until their canvas is rendered
            var hits = new List<RaycastResult>();
            eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = s_pressPosition }, hits);
            Assume.That(hits.Select(x => x.gameObject).FirstOrDefault(), Is.EqualTo(expected));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnDraggableAndMovedBeyondThreshold_CapturesStartDragActionAtExceedingPosition(
            [Values] PointerType pointer)
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DragAsync(device);

            var actual = InPhase(await ReadDragActionsAsync(), ParallelActionPhase.Start);
            Assert.That(actual, Has.Count.EqualTo(1), "start count");
            Assert.That(actual[0].DragTarget.Name, Is.EqualTo(DraggableName), "drag target");
            Assert.That(actual[0].BeginPosition, Is.EqualTo(s_beyondThresholdPosition), "begin position");
            Assert.That(actual[0].Screenshot, Is.Null, "screenshot");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DraggingAndReleased_CapturesEndDragActionWithScreenshot([Values] PointerType pointer)
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DragAsync(device);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual.Select(x => x.ActionPhase),
                Is.EqualTo(new[] { ParallelActionPhase.Start, ParallelActionPhase.End }), "phases");
            Assert.That(actual[1].ActionId, Is.EqualTo(actual[0].ActionId), "action ID");
            Assert.That(actual[1].DragTarget.Name, Is.EqualTo(DraggableName), "drag target");
            Assert.That(actual[1].BeginPosition, Is.EqualTo(s_beyondThresholdPosition), "begin position");
            Assert.That(actual[1].EndPosition, Is.EqualTo(s_endPosition), "end position");
            Assert.That(actual[1].Screenshot, Is.Not.Null, "screenshot");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnDraggableAndMovedBelowThresholdAndReleased_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DragBelowThresholdAsync(mouse);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnDraggableAndMovedBeyondThresholdInReleaseFrame_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, s_pressPosition);

            await ReleaseAsync(mouse, s_beyondThresholdPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TwoTouchesDraggedAtSameTime_CapturesStartAndEndDragActionOfEachTouch()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var touchscreen = InputSystem.AddDevice<Touchscreen>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(touchscreen, s_pressPosition);
            await PressAsync(touchscreen, s_pressPosition, SecondTouchId);

            await MoveAsync(touchscreen, s_beyondThresholdPosition);
            await MoveAsync(touchscreen, s_beyondThresholdPosition, SecondTouchId);
            await ReleaseAsync(touchscreen, s_endPosition);
            await ReleaseAsync(touchscreen, s_endPosition, SecondTouchId);

            var actual = await ReadDragActionsAsync();
            Assert.That(InPhase(actual, ParallelActionPhase.Start).Select(x => x.ActionId).Distinct().Count(),
                Is.EqualTo(2), "started drags");
            Assert.That(InPhase(actual, ParallelActionPhase.End).Select(x => x.ActionId).Distinct().Count(),
                Is.EqualTo(2), "ended drags");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DraggingAndMovedFurther_DoesNotCaptureAnotherStartDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await StartDragAsync(mouse);

            await MoveAsync(mouse, new Vector2(160, 130));
            await MoveAsync(mouse, s_endPosition);
            await ReleaseAsync(mouse, s_endPosition);

            var actual = InPhase(await ReadDragActionsAsync(), ParallelActionPhase.Start);
            Assert.That(actual.Select(x => x.BeginPosition), Is.EqualTo(new[] { s_beyondThresholdPosition }));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DragReceiverDestroyedWhileDragging_CapturesCancelDragActionWithoutScreenshot()
        {
            await CreateEventSystemAsync();
            var draggable = CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await StartDragAsync(mouse);

            Object.Destroy(draggable);
            await NextFramesAsync();

            var actual = await ReadDragActionsAsync();
            var start = InPhase(actual, ParallelActionPhase.Start).Single();
            var cancel = InPhase(actual, ParallelActionPhase.Cancel);
            Assert.That(cancel, Has.Count.EqualTo(1), "cancel count");
            Assert.That(cancel[0].ActionId, Is.EqualTo(start.ActionId), "action ID");
            Assert.That(cancel[0].Screenshot, Is.Null, "screenshot");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DragReceiverDestroyedWhileDraggingThenMovedAndReleased_DoesNotCaptureEndDragAction()
        {
            await CreateEventSystemAsync();
            var draggable = CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await StartDragAsync(mouse);
            Object.Destroy(draggable);
            await NextFramesAsync();

            await MoveAsync(mouse, s_endPosition);
            await ReleaseAsync(mouse, s_endPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual.Select(x => x.ActionPhase),
                Is.EqualTo(new[] { ParallelActionPhase.Start, ParallelActionPhase.Cancel }));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DragReceiverDestroyedAndReleasedInSameFrameWhileDragging_CapturesCancelDragActionWithoutEnd()
        {
            await CreateEventSystemAsync();
            var draggable = CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await StartDragAsync(mouse);

            QueuePointer(mouse, FirstTouchId, s_beyondThresholdPosition, TouchPhase.Ended);
            Object.Destroy(draggable); // Destroyed at the end of this frame; the release is processed in the next
            await NextFramesAsync();

            var actual = await ReadDragActionsAsync();
            Assert.That(actual.Select(x => x.ActionPhase),
                Is.EqualTo(new[] { ParallelActionPhase.Start, ParallelActionPhase.Cancel }));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SecondPointerPressedWhileDraggingThenFirstPointerReleased_CapturesOnlyStartDragAction()
        {
            await CreateEventSystemAsync(UIPointerBehavior.SingleUnifiedPointer);
            CreateDraggable(CreateCanvas());
            var touchscreen = InputSystem.AddDevice<Touchscreen>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await StartDragAsync(touchscreen);

            await PressAsync(touchscreen, s_pressPosition, SecondTouchId);
            await ReleaseAsync(touchscreen, s_beyondThresholdPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual.Select(x => x.ActionPhase), Is.EqualTo(new[] { ParallelActionPhase.Start }));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CaptureStoppedWhileDragging_CapturesOnlyStartDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await StartDragAsync(mouse);

            await StopCaptureAsync();
            await ReleaseAsync(mouse, s_beyondThresholdPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual.Select(x => x.ActionPhase), Is.EqualTo(new[] { ParallelActionPhase.Start }));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CaptureRestartedWhileDraggingThenReleased_DoesNotCaptureEndDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await StartDragAsync(mouse);

            await StopCaptureAsync();
            await StartCaptureAsync();
            await ReleaseAsync(mouse, s_beyondThresholdPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CapturerDeactivatedWhileDragging_CapturesCancelDragActionWithoutScreenshot(
            [Values] Deactivation by)
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            var sut = CreateSystemUnderTest();
            await StartCaptureAsync();
            await StartDragAsync(mouse);

            await DeactivateAsync(sut, by);

            var actual = await ReadDragActionsAsync();
            var start = InPhase(actual, ParallelActionPhase.Start).Single();
            var cancel = InPhase(actual, ParallelActionPhase.Cancel);
            Assert.That(cancel, Has.Count.EqualTo(1), "cancel count");
            Assert.That(cancel[0].ActionId, Is.EqualTo(start.ActionId), "action ID");
            Assert.That(cancel[0].Screenshot, Is.Null, "screenshot");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EventSystemUnavailableForOneFrameWhileDraggingThenReleased_CapturesOnlyStartDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await StartDragAsync(mouse);

            await MakeModuleUnavailableForOneFrameAsync();
            await ReleaseAsync(mouse, s_beyondThresholdPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual.Select(x => x.ActionPhase), Is.EqualTo(new[] { ParallelActionPhase.Start }));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CapturerReenabledAfterDisabledWhileDraggingThenReleased_CapturesOnlyStartAndCancelDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            var sut = CreateSystemUnderTest();
            await StartCaptureAsync();
            await StartDragAsync(mouse);

            await DisableAndEnableAsync(sut);
            await ReleaseAsync(mouse, s_beyondThresholdPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual.Select(x => x.ActionPhase),
                Is.EqualTo(new[] { ParallelActionPhase.Start, ParallelActionPhase.Cancel }));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            DragReceiverDestroyedBeforeDragStartThenMovedBeyondThresholdAndReleased_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync();
            var draggable = CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, s_pressPosition);

            Object.Destroy(draggable);
            await NextFramesAsync();
            await MoveBeyondThresholdAsync(mouse);
            await ReleaseAsync(mouse, s_endPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            SecondPointerPressedBeforeDragStartThenFirstPointerMovedBeyondThresholdAndReleased_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync(UIPointerBehavior.SingleUnifiedPointer);
            CreateDraggable(CreateCanvas());
            var touchscreen = InputSystem.AddDevice<Touchscreen>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DiscardStateAsync(touchscreen);
            await MoveBeyondThresholdAsync(touchscreen);
            await ReleaseAsync(touchscreen, s_endPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            SecondPointerDraggedBeyondThresholdAndReleasedWhileFirstPointerHeldAfterStateDiscarded_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync(UIPointerBehavior.SingleUnifiedPointer);
            CreateDraggable(CreateCanvas());
            var touchscreen = InputSystem.AddDevice<Touchscreen>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await DiscardStateAsync(touchscreen);

            await MoveBeyondThresholdAsync(touchscreen, SecondTouchId);
            await ReleaseAsync(touchscreen, s_endPosition, SecondTouchId);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            CaptureRestartedBeforeDragStartThenMovedBeyondThresholdAndReleased_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, s_pressPosition);

            await StopCaptureAsync();
            await StartCaptureAsync();
            await MoveBeyondThresholdAsync(mouse);
            await ReleaseAsync(mouse, s_endPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            EventSystemUnavailableForOneFrameBeforeDragStartThenMovedBeyondThresholdAndReleased_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, s_pressPosition);

            await MakeModuleUnavailableForOneFrameAsync();
            await MoveBeyondThresholdAsync(mouse);
            await ReleaseAsync(mouse, s_endPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        // Idle deactivates before the press; Pressed deactivates between the press and the moves.
        private async Task DeactivateInStateThenDragAsync(PointerDragCapturer sut, Mouse mouse, PressState state,
            Deactivation by)
        {
            if (state == PressState.Pressed)
            {
                await PressAsync(mouse, s_pressPosition);
            }

            await DeactivateAsync(sut, by);
            if (state == PressState.Idle)
            {
                await PressAsync(mouse, s_pressPosition);
            }

            await MoveBeyondThresholdAsync(mouse);
            await ReleaseAsync(mouse, s_endPosition);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CapturerDeactivatedWhileNotDragging_DoesNotCaptureDragAction(
            [Values] PressState state, [Values] Deactivation by)
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            var sut = CreateSystemUnderTest();
            await StartCaptureAsync();

            await DeactivateInStateThenDragAsync(sut, mouse, state, by);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnNonDraggableAndMovedBeyondThresholdAndReleased_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync();
            CreateNonDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DragAsync(mouse);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnNonDraggableAndEventOccurs_DoesNotCaptureDragAction(
            [Values] Occurrence @event)
        {
            await CreateEventSystemAsync(UIPointerBehavior.SingleUnifiedPointer);
            CreateNonDraggable(CreateCanvas());
            var touchscreen = InputSystem.AddDevice<Touchscreen>();
            var sut = CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(touchscreen, s_pressPosition);

            await OccurAsync(@event, sut, touchscreen);
            await MoveBeyondThresholdAsync(touchscreen);
            await ReleaseAsync(touchscreen, s_endPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            PressedWhileNotCapturingThenCaptureStartedAndMovedBeyondThresholdAndReleased_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await PressAsync(mouse, s_pressPosition);

            await StartCaptureAsync();
            await MoveBeyondThresholdAsync(mouse);
            await ReleaseAsync(mouse, s_endPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DraggedWhileEventSystemIsUnavailable_DoesNotCaptureDragAction()
        {
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await DestroyEventSystemCreatedByCaptureAsync();

            await DragAsync(mouse);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            FirstPointerReleasedAfterStateDiscardedThenSecondPointerDraggedBeyondThresholdAndReleased_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync(UIPointerBehavior.SingleUnifiedPointer);
            CreateDraggable(CreateCanvas());
            var touchscreen = InputSystem.AddDevice<Touchscreen>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await DiscardStateAsync(touchscreen);

            await ReleaseAsync(touchscreen, s_pressPosition);
            await MoveBeyondThresholdAsync(touchscreen, SecondTouchId);
            await ReleaseAsync(touchscreen, s_endPosition, SecondTouchId);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task AllPointersReleasedAfterStateDiscardedThenDraggedAgain_CapturesStartAndEndDragAction()
        {
            await CreateEventSystemAsync(UIPointerBehavior.SingleUnifiedPointer);
            CreateDraggable(CreateCanvas());
            var touchscreen = InputSystem.AddDevice<Touchscreen>();
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await DiscardStateAsync(touchscreen);
            await ReleaseAsync(touchscreen, s_pressPosition);
            await ReleaseAsync(touchscreen, s_pressPosition, SecondTouchId);

            await DragAsync(touchscreen);

            var actual = await ReadDragActionsAsync();
            Assert.That(InPhase(actual, ParallelActionPhase.Start).Select(x => x.BeginPosition),
                Is.EqualTo(new[] { s_beyondThresholdPosition }), "start");
            Assert.That(InPhase(actual, ParallelActionPhase.End).Select(x => x.EndPosition),
                Is.EqualTo(new[] { s_endPosition }), "end");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task StateDiscardedAndEventOccurs_DoesNotCaptureDragAction(
            [Values(Occurrence.CaptureStopped, Occurrence.EventSystemUnavailable, Occurrence.CapturerDisabled,
                Occurrence.CapturerDestroyed)]
            Occurrence @event)
        {
            await CreateEventSystemAsync(UIPointerBehavior.SingleUnifiedPointer);
            CreateDraggable(CreateCanvas());
            var touchscreen = InputSystem.AddDevice<Touchscreen>();
            var sut = CreateSystemUnderTest();
            await StartCaptureAsync();
            await DiscardStateAsync(touchscreen);

            await OccurAsync(@event, sut, touchscreen);
            await MoveBeyondThresholdAsync(touchscreen);
            await ReleaseAsync(touchscreen, s_endPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            CapturerReenabledAfterDisabledBeforeDragStartThenMovedBeyondThresholdAndReleased_DoesNotCaptureDragAction()
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            var sut = CreateSystemUnderTest();
            await StartCaptureAsync();
            await PressAsync(mouse, s_pressPosition);

            await DisableAndEnableAsync(sut);
            await MoveBeyondThresholdAsync(mouse);
            await ReleaseAsync(mouse, s_endPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        private static GameObject CreateChildOfDraggable(GameObject canvas) =>
            CreateStretchedImage(CreateDraggable(canvas), "Child");

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnChildOfDraggableAndDraggedAndReleased_CapturesDragActionsTargetingDraggable()
        {
            var eventSystem = await CreateEventSystemAsync();
            var child = CreateChildOfDraggable(CreateCanvas());
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await AssumeTopmostHitIsAsync(eventSystem, child);
            await StartCaptureAsync();

            await DragAsync(mouse);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual.Select(x => (x.ActionPhase, x.DragTarget.Name)), Is.EqualTo(new[]
            {
                (ParallelActionPhase.Start, DraggableName),
                (ParallelActionPhase.End, DraggableName),
            }));
        }

        private static ButtonControl GetSubmitButton(SubmitDevice device) => device switch
        {
            SubmitDevice.Keyboard => InputSystem.AddDevice<Keyboard>().enterKey,
            _ => InputSystem.AddDevice<Gamepad>().buttonSouth,
        };

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SubmitPressedOnSelectedDraggable_DoesNotCaptureDragAction([Values] SubmitDevice device)
        {
            var eventSystem = await CreateEventSystemAsync();
            var draggable = CreateDraggable(CreateCanvas());
            var submitButton = GetSubmitButton(device);
            CreateSystemUnderTest();
            await StartCaptureAsync();
            eventSystem.SetSelectedGameObject(draggable);

            _input.Press(submitButton, queueEventOnly: true);
            await NextFramesAsync();
            Assume.That(submitButton.isPressed, Is.True);
            _input.Release(submitButton, queueEventOnly: true);
            await NextFramesAsync();

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public void AddedWhileUpdateModeIsNotDynamicUpdate_LogsWarning()
        {
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsInFixedUpdate;
            var spyLogHandler = new SpyLogHandler();
            Debug.unityLogger.logHandler = spyLogHandler;

            var sut = CreateSystemUnderTest();

            Assert.That(spyLogHandler.Logs, Has.Some.Matches<(LogType LogType, Object? Context, string Message)>(x =>
                x.LogType == LogType.Warning && x.Context == sut &&
                x.Message.Contains(nameof(InputSettings.UpdateMode.ProcessEventsInFixedUpdate))));
        }

        private static GameObject CreateDraggableUnderUkaiUI() =>
            CreateDraggable(UkaiCanvas.GetInstance(1).CanvasRoot!);

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task PressedOnDraggableUnderUkaiUIAndMovedBeyondThresholdAndReleased_DoesNotCaptureDragAction()
        {
            var eventSystem = await CreateEventSystemAsync();
            var draggable = CreateDraggableUnderUkaiUI();
            var mouse = InputSystem.AddDevice<Mouse>();
            CreateSystemUnderTest();
            await AssumeTopmostHitIsAsync(eventSystem, draggable);
            await StartCaptureAsync();

            await DragAsync(mouse);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            PressedOnDraggableAndMovedBelowThresholdAndReleased_InputsOtherThanPressTargetAndMovementDoNotAffectCapture(
                [Values] PointerType pointer)
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DragBelowThresholdAsync(device);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            PressedOnNonDraggableAndMovedBeyondThresholdAndReleased_InputsOtherThanPressTargetDoNotAffectCapture(
                [Values] PointerType pointer)
        {
            await CreateEventSystemAsync();
            CreateNonDraggable(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await StartCaptureAsync();

            await DragAsync(device);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            PressedWhileNotCapturingThenCaptureStartedAndMovedBeyondThresholdAndReleased_InputsOtherThanCaptureStateDoNotAffectCapture(
                [Values] PointerType pointer)
        {
            await CreateEventSystemAsync();
            CreateDraggable(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await PressAsync(device, s_pressPosition);

            await StartCaptureAsync();
            await MoveBeyondThresholdAsync(device);
            await ReleaseAsync(device, s_endPosition);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DraggedWhileEventSystemIsUnavailable_InputsOtherThanEventSystemDoNotAffectCapture(
            [Values] PointerType pointer)
        {
            CreateDraggable(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await StartCaptureAsync();
            await DestroyEventSystemCreatedByCaptureAsync();

            await DragAsync(device);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            PressedOnChildOfDraggableAndDraggedAndReleased_InputsOtherThanPressTargetDoNotAffectDragTarget(
                [Values] PointerType pointer)
        {
            var eventSystem = await CreateEventSystemAsync();
            var child = CreateChildOfDraggable(CreateCanvas());
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await AssumeTopmostHitIsAsync(eventSystem, child);
            await StartCaptureAsync();

            await DragAsync(device);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual.Select(x => (x.ActionPhase, x.DragTarget.Name)), Is.EqualTo(new[]
            {
                (ParallelActionPhase.Start, DraggableName),
                (ParallelActionPhase.End, DraggableName),
            }));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            PressedOnDraggableUnderUkaiUIAndMovedBeyondThresholdAndReleased_InputsOtherThanPressTargetDoNotAffectCapture(
                [Values] PointerType pointer)
        {
            var eventSystem = await CreateEventSystemAsync();
            var draggable = CreateDraggableUnderUkaiUI();
            var device = AddDevice(pointer);
            CreateSystemUnderTest();
            await AssumeTopmostHitIsAsync(eventSystem, draggable);
            await StartCaptureAsync();

            await DragAsync(device);

            var actual = await ReadDragActionsAsync();
            Assert.That(actual, Is.Empty);
        }
    }
}
