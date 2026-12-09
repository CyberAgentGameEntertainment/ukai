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

            if (_waitingForAllReleased)
            {
                if (IsAnyPressed(action))
                {
                    return;
                }

                _waitingForAllReleased = false;
            }

            if (action.WasPressedThisFrame() && _press == null)
            {
                OnPressed(eventSystem!, action.activeControl);
            }

            if (_press == null)
            {
                return;
            }

            if (IsAnotherPointerPressed(action, _press.Pointer))
            {
                Discard();
                return;
            }

            OnHeld(eventSystem!, _press);

            // The leftClick action is PassThrough, so its press state follows whichever control changed last;
            // activeControl tells which pointer was released.
            if (action.WasReleasedThisFrame() && PointerKey.Of(action.activeControl).Equals(_press.Pointer))
            {
                OnReleased(eventSystem!, _press);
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
            if (!TryGetPosition(control, out var position))
            {
                return;
            }

            var hit = PointerRaycast.RaycastTopmost(eventSystem, position, _raycastBuffer);
            var clickReceiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            var downReceiver = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit);
            _press = new Press(PointerKey.Of(control), control!, position, clickReceiver,
                downReceiver != null ? downReceiver : clickReceiver,
                ExecuteEvents.GetEventHandler<IDragHandler>(hit));
        }

        private static void OnHeld(EventSystem eventSystem, Press press)
        {
            if (press.IsCancelled || press.DragReceiver == null || press.DragReceiver == press.DownReceiver ||
                !TryGetPosition(press.Control, out var position))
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

        private static bool IsAnyPressed(InputAction action)
        {
            foreach (var control in action.controls)
            {
                if (control is ButtonControl { isPressed: true })
                {
                    return true;
                }
            }

            return false;
        }

        // Scans the controls instead of waiting for WasPressedThisFrame: the PassThrough leftClick action is
        // already pressed by the first pointer, so a second press does not raise it.
        private static bool IsAnotherPointerPressed(InputAction action, PointerKey pointer)
        {
            foreach (var control in action.controls)
            {
                if (control is ButtonControl { isPressed: true } && !PointerKey.Of(control).Equals(pointer))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetPosition(InputControl? control, out Vector2 position)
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

        /// <summary>
        /// Identifies a pointer: a touch by its touch ID, since every touch is on the same <see cref="Touchscreen"/>,
        /// and any other pointer by its device.
        /// </summary>
        private readonly struct PointerKey : System.IEquatable<PointerKey>
        {
            private readonly InputDevice? _device;
            private readonly int _touchId;

            private PointerKey(InputDevice? device, int touchId)
            {
                _device = device;
                _touchId = touchId;
            }

            public static PointerKey Of(InputControl? control) => control switch
            {
                { parent: TouchControl touch } => new PointerKey(touch.device, touch.touchId.ReadValue()),
                _ => new PointerKey(control?.device, 0),
            };

            public bool Equals(PointerKey other) => _device == other._device && _touchId == other._touchId;
        }

        private sealed class Press
        {
            public Press(PointerKey pointer, InputControl control, Vector2 position, GameObject? clickReceiver,
                GameObject? downReceiver, GameObject? dragReceiver)
            {
                Pointer = pointer;
                Control = control;
                Position = position;
                ClickReceiver = clickReceiver;
                DownReceiver = downReceiver;
                DragReceiver = dragReceiver;
            }

            public PointerKey Pointer { get; }
            public InputControl Control { get; }
            public Vector2 Position { get; }
            public GameObject? ClickReceiver { get; }
            public GameObject? DownReceiver { get; }
            public GameObject? DragReceiver { get; }
            public bool IsCancelled { get; set; }
        }
    }
}
