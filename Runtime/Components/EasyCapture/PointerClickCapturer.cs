// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace Ukai.Components.EasyCapture
{
    /// <summary>
    /// Captures pointer (mouse, pen, and touch) clicks on any object with an
    /// <see cref="IPointerClickHandler"/> as <see cref="ClickAction"/>s.
    /// Place one in a scene; it reads the actions of the <c>InputSystemUIInputModule</c> before the EventSystem
    /// updates, so it neither intercepts nor changes the game's events.
    /// </summary>
    [AddComponentMenu("Ukai/Pointer Click Capturer")]
    // Not -1000: EventSystem's own execution order is -1000, and scripts of the same order run in no
    // guaranteed order, so the EventSystem could deliver the click before this captures it.
    [DefaultExecutionOrder(-1001)]
    public sealed class PointerClickCapturer : MonoBehaviour
    {
        private readonly InputModuleResolver _inputModuleResolver = new();
        private readonly List<RaycastResult> _raycastBuffer = new();

        private Press? _press;

        // Set when a press is discarded, so that no pointer is captured until all pointers are released.
        private bool _waitingForAllReleased;

        private void Awake()
        {
            InputModuleResolver.CheckEnvironment(this);
        }

        private void Update()
        {
            var eventSystem = EventSystem.current;
            if (!CaptureController.Instance.IsCapturing ||
                !_inputModuleResolver.TryGetModule(eventSystem, out var module))
            {
                Discard();
                return;
            }

            var action = module.leftClick != null ? module.leftClick.action : null;
            if (action == null)
            {
                return;
            }

            if (IsWaitingForAllReleased(action))
            {
                return;
            }

            ProcessLeftClick(eventSystem, action);
        }

        private bool IsWaitingForAllReleased(InputAction action)
        {
            _waitingForAllReleased = _waitingForAllReleased && IsAnyPressed(action);
            return _waitingForAllReleased;
        }

        private void ProcessLeftClick(EventSystem eventSystem, InputAction action)
        {
            if (action.WasPressedThisFrame() && _press == null)
            {
                OnPressed(eventSystem, action.activeControl);
            }

            if (_press == null)
            {
                return;
            }

            // The leftClick action is PassThrough, so its press state follows whichever control changed last;
            // activeControl tells which pointer was released. A tracked control that is up without that release
            // means another pointer was pressed and released within the frame and took the action's state.
            var released = action.WasReleasedThisFrame() && PointerOf(action.activeControl) == _press.Pointer;
            if (IsAnyPressed(action, except: _press.Pointer) ||
                (!released && _press.Control is ButtonControl { isPressed: false }))
            {
                Discard();
                return;
            }

            OnHeld(eventSystem, _press);

            if (released)
            {
                OnReleased(eventSystem, _press);
                _press = null;
            }
        }

        private void OnDisable()
        {
            Discard();
        }

        private void Discard()
        {
            _waitingForAllReleased |= _press != null;
            _press = null;
        }

        private void OnPressed(EventSystem eventSystem, InputControl? control)
        {
            if (control == null || !TryGetPosition(control, out var position))
            {
                return;
            }

            var hit = PointerRaycast.RaycastTopmost(eventSystem, position, _raycastBuffer);
            var clickReceiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            var downReceiver = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit);
            if (downReceiver == null)
            {
                downReceiver = clickReceiver;
            }

            var dragReceiver = ExecuteEvents.GetEventHandler<IDragHandler>(hit);
            _press = new Press(PointerOf(control), control, position, clickReceiver,
                dragReceiver != null && dragReceiver != downReceiver);
        }

        private static void OnHeld(EventSystem eventSystem, Press press)
        {
            if (press.IsCancelled || !press.CanBeCancelledByDrag || !TryGetPosition(press.Control, out var position))
            {
                return;
            }

            press.IsCancelled = PointerRaycast.ExceedsDragThreshold(eventSystem, press.Position, position);
        }

        private void OnReleased(EventSystem eventSystem, Press press)
        {
            if (press.IsCancelled || press.ClickReceiver == null || !TryGetPosition(press.Control, out var position))
            {
                return;
            }

            var hit = PointerRaycast.RaycastTopmost(eventSystem, position, _raycastBuffer);
            var clickReceiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            if (clickReceiver != press.ClickReceiver ||
                (clickReceiver.TryGetComponent<Selectable>(out var selectable) && !selectable.IsInteractable()))
            {
                return;
            }

            var clickAction = clickReceiver.TryGetComponent<Button>(out var button)
                ? new ClickAction(button, position)
                : new ClickAction(clickReceiver, position);
            CaptureController.Instance.CaptureActionAsync(clickAction).Forget();
        }

        // Scans the controls instead of waiting for WasPressedThisFrame: the PassThrough leftClick action is
        // already pressed by the first pointer, so a second press does not raise it.
        private static bool IsAnyPressed(InputAction action, (InputDevice?, int)? except = null)
        {
            foreach (var control in action.controls)
            {
                if (control is ButtonControl { isPressed: true } && PointerOf(control) != except)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetPosition(InputControl control, out Vector2 position)
        {
            switch (control)
            {
                case { parent: TouchControl touch }:
                    position = touch.position.ReadValue();
                    return true;
                case { device: Pointer pointer }:
                    position = pointer.position.ReadValue();
                    return true;
                default:
                    position = default;
                    return false;
            }
        }

        // A touch is identified by its touch ID, since every touch is on the same Touchscreen, and any other
        // pointer by its device.
        private static (InputDevice?, int) PointerOf(InputControl? control) => control switch
        {
            { parent: TouchControl touch } => (touch.device, touch.touchId.ReadValue()),
            _ => (control?.device, 0),
        };

        private sealed class Press
        {
            public Press((InputDevice?, int) pointer, InputControl control, Vector2 position,
                GameObject? clickReceiver, bool canBeCancelledByDrag)
            {
                Pointer = pointer;
                Control = control;
                Position = position;
                ClickReceiver = clickReceiver;
                CanBeCancelledByDrag = canBeCancelledByDrag;
            }

            public (InputDevice?, int) Pointer { get; }
            public InputControl Control { get; }
            public Vector2 Position { get; }
            public GameObject? ClickReceiver { get; }

            // The drag receiver exists and differs from the Down receiver, as InputSystemUIInputModule requires
            // to clear eligibleForClick.
            public bool CanBeCancelledByDrag { get; }
            public bool IsCancelled { get; set; }
        }
    }
}
