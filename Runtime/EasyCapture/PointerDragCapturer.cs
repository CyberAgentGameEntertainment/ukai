// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.EasyCapture
{
    /// <summary>
    /// Captures pointer (mouse, pen, and touch) drags of any object with an <see cref="IDragHandler"/> as
    /// <see cref="DragAction"/>s.
    /// Place one in a scene; it reads the actions of the <c>InputSystemUIInputModule</c> before the EventSystem
    /// updates, so it neither intercepts nor changes the game's events.
    /// </summary>
    [AddComponentMenu("Ukai/Pointer Drag Capturer")]
    // Not -1000: EventSystem's own execution order is -1000, and scripts of the same order run in no
    // guaranteed order, so the EventSystem could deliver the drag before this captures it.
    [DefaultExecutionOrder(-1001)]
    public sealed class PointerDragCapturer : MonoBehaviour
    {
        private readonly List<RaycastResult> _raycastBuffer = new();
        private PointerTracker<Drag> _pointerTracker = null!; // Set in Awake: a field initializer cannot bind methods

        private bool _isDisabling;

        private void Awake()
        {
            InputModuleResolver.CheckEnvironment(this);
            _pointerTracker = new PointerTracker<Drag>(OnPressed, OnHeld, OnReleased, OnDiscarded);
        }

        private void Update()
        {
            _pointerTracker.Update();
        }

        private void OnDisable()
        {
            _isDisabling = true;
            _pointerTracker.Discard();
            _isDisabling = false;
        }

        private static void CaptureCancel(Drag drag)
        {
            if (drag.Action != null)
            {
                CaptureController.Instance.CaptureActionAsync(drag.Action.CreateCancelAction(), false).AsUniTask()
                    .Forget();
                drag.Action = null;
            }
        }

        // Only a disabled capturer cancels: a drag discarded for another reason goes on in the game, and the
        // replay handles a Start without its End.
        private void OnDiscarded(Drag drag)
        {
            if (_isDisabling)
            {
                CaptureCancel(drag);
            }
        }

        private Drag OnPressed(EventSystem eventSystem, Vector2 position)
        {
            var hit = PointerRaycast.RaycastTopmost(eventSystem, position, _raycastBuffer);
            return new Drag(ExecuteEvents.GetEventHandler<IDragHandler>(hit), position);
        }

        private static void OnHeld(Drag drag, EventSystem eventSystem, Vector2 position)
        {
            // `== null` rather than `is null`: a destroyed receiver must count as null.
            if (drag.Receiver == null)
            {
                CaptureCancel(drag);
                return;
            }

            if (drag.Action != null || !PointerRaycast.ExceedsDragThreshold(eventSystem, drag.PressPosition, position))
            {
                return;
            }

            drag.Action = new DragAction(drag.Receiver, position);
            CaptureController.Instance.CaptureActionAsync(drag.Action, false).AsUniTask().Forget();
        }

        private static void OnReleased(Drag drag, EventSystem eventSystem, Vector2 position)
        {
            // `== null` rather than `is null`: a destroyed receiver must count as null.
            if (drag.Receiver == null)
            {
                CaptureCancel(drag);
            }
            else if (drag.Action != null)
            {
                CaptureController.Instance.CaptureActionAsync(drag.Action.CreateEndAction(position)).AsUniTask()
                    .Forget();
            }
        }

        private sealed class Drag
        {
            public Drag(GameObject? receiver, Vector2 pressPosition)
            {
                Receiver = receiver;
                PressPosition = pressPosition;
            }

            public GameObject? Receiver { get; }
            public Vector2 PressPosition { get; }
            public DragAction? Action { get; set; }
        }
    }
}
