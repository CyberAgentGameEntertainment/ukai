// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.Components.EasyCapture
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
        private PointerTracker _pointerTracker = null!; // Set in Awake: a field initializer cannot bind methods

        private GameObject? _dragReceiver;
        private Vector2 _pressPosition;
        private DragAction? _dragAction;

        private void Awake()
        {
            InputModuleResolver.CheckEnvironment(this);
            _pointerTracker = new PointerTracker(OnPressed, OnHeld, OnReleased, Clear);
        }

        private void Update()
        {
            _pointerTracker.Update();
        }

        private void OnDisable()
        {
            CaptureCancel();
            _pointerTracker.Discard();
        }

        private void CaptureCancel()
        {
            if (_dragAction != null)
            {
                CaptureController.Instance.CaptureActionAsync(_dragAction.CreateCancelAction(), false).Forget();
            }
        }

        private void Clear()
        {
            _dragReceiver = null;
            _dragAction = null;
        }

        private void OnPressed(EventSystem eventSystem, Vector2 position)
        {
            var hit = PointerRaycast.RaycastTopmost(eventSystem, position, _raycastBuffer);
            _dragReceiver = ExecuteEvents.GetEventHandler<IDragHandler>(hit);
            _pressPosition = position;
        }

        private void OnHeld(EventSystem eventSystem, Vector2 position)
        {
            // `== null` rather than `is null`: a destroyed receiver must count as null.
            if (_dragReceiver == null)
            {
                CaptureCancel();
                _dragAction = null;
                return;
            }

            if (_dragAction != null || !PointerRaycast.ExceedsDragThreshold(eventSystem, _pressPosition, position))
            {
                return;
            }

            _dragAction = new DragAction(_dragReceiver, position);
            CaptureController.Instance.CaptureActionAsync(_dragAction, false).Forget();
        }

        private void OnReleased(EventSystem eventSystem, Vector2 position)
        {
            // `== null` rather than `is null`: a destroyed receiver must count as null.
            if (_dragReceiver == null)
            {
                CaptureCancel();
            }
            else if (_dragAction != null)
            {
                CaptureController.Instance.CaptureActionAsync(_dragAction.CreateEndAction(position)).Forget();
            }

            Clear();
        }
    }
}
