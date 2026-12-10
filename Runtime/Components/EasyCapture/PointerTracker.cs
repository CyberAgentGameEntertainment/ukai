// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Ukai.Components.EasyCapture
{
    /// <summary>
    /// Tracks a single pointer through the <c>leftClick</c> action of the <c>InputSystemUIInputModule</c> for the
    /// pointer capturers: calls them back when it is pressed, held, and released, and when its state is discarded.
    /// </summary>
    internal sealed class PointerTracker
    {
        private readonly InputModuleResolver _inputModuleResolver = new();
        private readonly Action<EventSystem, Vector2> _pressed;
        private readonly Action<EventSystem, Vector2> _held;
        private readonly Action<EventSystem, Vector2> _released;
        private readonly Action _discarded;

        private (InputDevice?, int) _pointer;
        private InputControl? _control;

        // Set when a press is discarded, so that no pointer is captured until all pointers are released.
        private bool _waitingForAllReleased;

        public PointerTracker(Action<EventSystem, Vector2> pressed, Action<EventSystem, Vector2> held,
            Action<EventSystem, Vector2> released, Action discarded)
        {
            _pressed = pressed;
            _held = held;
            _released = released;
            _discarded = discarded;
        }

        public void Update()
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

        /// <summary>
        /// Discards the state of the tracked pointer; no pointer is tracked until all pointers are released.
        /// </summary>
        public void Discard()
        {
            if (_control == null)
            {
                return;
            }

            _waitingForAllReleased = true;
            _control = null;
            _discarded();
        }

        private bool IsWaitingForAllReleased(InputAction action)
        {
            _waitingForAllReleased = _waitingForAllReleased && IsAnyPressed(action);
            return _waitingForAllReleased;
        }

        private void ProcessLeftClick(EventSystem eventSystem, InputAction action)
        {
            if (action.WasPressedThisFrame() && _control == null)
            {
                OnPressed(eventSystem, action.activeControl);
            }

            if (_control == null)
            {
                return;
            }

            // The leftClick action is PassThrough, so its press state follows whichever control changed last;
            // activeControl tells which pointer was released. A tracked control that is up without that release
            // means another pointer was pressed and released within the frame and took the action's state.
            var released = action.WasReleasedThisFrame() && PointerOf(action.activeControl) == _pointer;
            if (IsAnyPressed(action, except: _pointer) ||
                (!released && _control is ButtonControl { isPressed: false }))
            {
                // The game still handles both pointers, so the operations dropped here are missing from the
                // capture; the log is the only trace of them.
                Debug.LogWarning("Ukai: Another pointer was pressed during a gesture. " +
                                 "Pointer capture ignores every pointer until all pointers are released.");
                Discard();
                return;
            }

            var control = _control;
            if (released)
            {
                _control = null;
            }

            if (!TryGetPosition(control, out var position))
            {
                return;
            }

            // Not held and then released: InputSystemUIInputModule handles the release before it checks the drag
            // threshold, so a move in the frame of the release neither cancels a click nor begins a drag.
            if (released)
            {
                _released(eventSystem, position);
            }
            else
            {
                _held(eventSystem, position);
            }
        }

        private void OnPressed(EventSystem eventSystem, InputControl? control)
        {
            if (control == null || !TryGetPosition(control, out var position))
            {
                return;
            }

            _pointer = PointerOf(control);
            _control = control;
            _pressed(eventSystem, position);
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
    }
}
