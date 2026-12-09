// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.EventSystems;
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
        private readonly List<RaycastResult> _raycastBuffer = new();
        private PointerTracker _pointerTracker = null!; // Set in Awake: a field initializer cannot bind methods

        private Press? _press;

        private void Awake()
        {
            InputModuleResolver.CheckEnvironment(this);
            _pointerTracker = new PointerTracker(OnPressed, OnHeld, OnReleased, () => _press = null);
        }

        private void Update()
        {
            _pointerTracker.Update();
        }

        private void OnDisable()
        {
            _pointerTracker.Discard();
        }

        private void OnPressed(EventSystem eventSystem, Vector2 position)
        {
            var hit = PointerRaycast.RaycastTopmost(eventSystem, position, _raycastBuffer);
            var clickReceiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            var downReceiver = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit);
            if (downReceiver == null)
            {
                downReceiver = clickReceiver;
            }

            var dragReceiver = ExecuteEvents.GetEventHandler<IDragHandler>(hit);
            _press = new Press(position, clickReceiver, dragReceiver != null && dragReceiver != downReceiver);
        }

        private void OnHeld(EventSystem eventSystem, Vector2 position)
        {
            if (_press == null || _press.IsCancelled || !_press.CanBeCancelledByDrag)
            {
                return;
            }

            _press.IsCancelled = PointerRaycast.ExceedsDragThreshold(eventSystem, _press.Position, position);
        }

        private void OnReleased(EventSystem eventSystem, Vector2 position)
        {
            var press = _press;
            _press = null;
            if (press == null || press.IsCancelled || press.ClickReceiver == null)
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

        private sealed class Press
        {
            public Press(Vector2 position, GameObject? clickReceiver, bool canBeCancelledByDrag)
            {
                Position = position;
                ClickReceiver = clickReceiver;
                CanBeCancelledByDrag = canBeCancelledByDrag;
            }

            public Vector2 Position { get; }
            public GameObject? ClickReceiver { get; }

            // The drag receiver exists and differs from the Down receiver, as InputSystemUIInputModule requires
            // to clear eligibleForClick.
            public bool CanBeCancelledByDrag { get; }
            public bool IsCancelled { get; set; }
        }
    }
}
