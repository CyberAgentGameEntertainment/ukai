// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;

namespace Ukai.EasyCapture
{
    /// <summary>
    /// Tracks the pointers bound to the <c>leftClick</c> action of the <c>InputSystemUIInputModule</c> for the
    /// pointer capturers: calls them back when a pointer is pressed, held, and released, and when its gesture is
    /// discarded.
    /// Pointers that the module handles as one pointer, depending on its <c>pointerBehavior</c>, share one gesture.
    /// </summary>
    /// <typeparam name="TGesture">The state that a capturer keeps from the press to the release of a pointer.</typeparam>
    internal sealed class PointerTracker<TGesture> where TGesture : class
    {
        // The key of the pointers that the module handles as one pointer.
        // One instance per closed generic type is fine: the key only has to differ from the other keys of one tracker.
        // ReSharper disable once StaticMemberInGenericType
        private static readonly object s_sharedPointer = new();

        private readonly InputModuleResolver _inputModuleResolver = new();
        private readonly Dictionary<object, Pointer> _pointers = new();
        private readonly Func<EventSystem, Vector2, TGesture> _pressed;
        private readonly Action<TGesture, EventSystem, Vector2> _held;
        private readonly Action<TGesture, EventSystem, Vector2> _released;
        private readonly Action<TGesture> _discarded;

        public PointerTracker(Func<EventSystem, Vector2, TGesture> pressed,
            Action<TGesture, EventSystem, Vector2> held, Action<TGesture, EventSystem, Vector2> released,
            Action<TGesture> discarded)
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

            // Not `module.leftClick?.action`: `?.` skips Unity's destroyed-object check.
            var action = module.leftClick != null ? module.leftClick.action : null;
            if (action == null)
            {
                return;
            }

            ReadControls(action, module.pointerBehavior);
            foreach (var pointer in _pointers.Values)
            {
                Process(pointer, eventSystem);
            }
        }

        /// <summary>
        /// Discards the gestures of all pointers; a pointer is not tracked again until the pointers sharing its
        /// gesture are all released.
        /// </summary>
        public void Discard()
        {
            foreach (var pointer in _pointers.Values)
            {
                Discard(pointer);
            }
        }

        private void Discard(Pointer pointer)
        {
            if (pointer.Gesture == null)
            {
                return;
            }

            var gesture = pointer.Gesture;
            pointer.WaitingForAllReleased = true;
            pointer.Control = null;
            pointer.Gesture = null;
            _discarded(gesture);
        }

        // Reads each control instead of the action: the leftClick action is PassThrough, so its state follows
        // whichever control changed last and does not tell a second pointer pressed while the first is held.
        private void ReadControls(InputAction action, UIPointerBehavior pointerBehavior)
        {
            foreach (var pointer in _pointers.Values)
            {
                pointer.PressedCount = 0;
                pointer.PressedThisFrame = null;
            }

            foreach (var control in action.controls)
            {
                if (control is not ButtonControl button || !TryGetPosition(button, out _))
                {
                    continue;
                }

                var key = KeyOf(button, pointerBehavior);
                if (!_pointers.TryGetValue(key, out var pointer))
                {
                    pointer = new Pointer();
                    _pointers.Add(key, pointer);
                }

                var pressedThisFrame = button.wasPressedThisFrame;
                if (button.isPressed)
                {
                    pointer.PressedCount++;
                }

                // ButtonControl can miss a press and release within one frame until the first input update after
                // its first read; the action tells them of its last changed control.
                var tappedThisFrame = !button.isPressed && action.activeControl == button &&
                                      action.WasPressedThisFrame() && action.WasReleasedThisFrame();
                if ((pressedThisFrame || tappedThisFrame) && pointer.PressedThisFrame == null)
                {
                    pointer.PressedThisFrame = button;
                }
            }
        }

        private void Process(Pointer pointer, EventSystem eventSystem)
        {
            if (pointer.WaitingForAllReleased)
            {
                pointer.WaitingForAllReleased = pointer.PressedCount > 0;
                if (pointer.WaitingForAllReleased)
                {
                    return;
                }
            }

            var wasTracking = pointer.Control != null;
            if (!wasTracking && !TryPress(pointer, eventSystem))
            {
                return;
            }

            var control = pointer.Control!;
            var released = !control.isPressed && (control.wasReleasedThisFrame || control == pointer.PressedThisFrame);
            if (pointer.PressedCount > (control.isPressed ? 1 : 0) || (!released && !control.isPressed))
            {
                // The game still handles the pointers, so the operations dropped here are missing from the
                // capture; the log is the only trace of them.
                Debug.LogWarning("Ukai: Another pointer was pressed during a gesture. " +
                                 "Pointer capture ignores every pointer until all pointers are released.");
                Discard(pointer);
                return;
            }

            var gesture = pointer.Gesture!;
            if (!released)
            {
                if (TryGetPosition(control, out var heldPosition))
                {
                    _held(gesture, eventSystem, heldPosition);
                }

                return;
            }

            // Not held and then released: InputSystemUIInputModule handles the release before it checks the drag
            // threshold, so a move in the frame of the release neither cancels a click nor begins a drag.
            pointer.Control = null;
            pointer.Gesture = null;
            if (TryGetPosition(control, out var position))
            {
                _released(gesture, eventSystem, position);
            }

            // A touch released and pressed again within the frame.
            if (wasTracking)
            {
                TryPress(pointer, eventSystem);
            }
        }

        private bool TryPress(Pointer pointer, EventSystem eventSystem)
        {
            var control = pointer.PressedThisFrame;
            if (control == null || !TryGetPosition(control, out var position))
            {
                return false;
            }

            pointer.Control = control;
            pointer.Gesture = _pressed(eventSystem, position);
            return true;
        }

        // Follows how InputSystemUIInputModule allocates its pointer states: one for everything, one per touch
        // and one for all mice and pens, or one per touch and device.
        private static object KeyOf(InputControl control, UIPointerBehavior pointerBehavior)
        {
            if (pointerBehavior == UIPointerBehavior.SingleUnifiedPointer)
            {
                return s_sharedPointer;
            }

            if (control.parent is TouchControl touch)
            {
                return touch;
            }

            return pointerBehavior == UIPointerBehavior.AllPointersAsIs ? control.device : s_sharedPointer;
        }

        private static bool TryGetPosition(InputControl control, out Vector2 position)
        {
            switch (control)
            {
                case { parent: TouchControl touch }:
                    position = touch.position.ReadValue();
                    return true;
                case { device: UnityEngine.InputSystem.Pointer device }:
                    position = device.position.ReadValue();
                    return true;
                default:
                    position = default;
                    return false;
            }
        }

        private sealed class Pointer
        {
            public ButtonControl? Control;
            public TGesture? Gesture;

            // Set when a gesture is discarded, so that nothing is captured until the pointers are all released.
            public bool WaitingForAllReleased;

            public int PressedCount;
            public ButtonControl? PressedThisFrame;
        }
    }
}
