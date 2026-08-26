// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.InputSystem;

namespace Ukai.TestDoubles
{
    [RequireComponent(typeof(PlayerInput))]
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class FakeCharacterController : MonoBehaviour
    {
        // null! instead of nullable: Awake assigns both before any Update dereferences them.
        private Camera _camera = null!;
        private InputAction _moveAction = null!;

        private void Awake()
        {
            var playerInput = GetComponent<PlayerInput>();
            _camera = playerInput.camera;
            _moveAction = playerInput.actions["Player/Move"];
        }

        private void Update()
        {
            var forward = _camera.transform.forward;
            forward.y = 0;
            forward.Normalize();
            var right = _camera.transform.right;
            right.y = 0;
            right.Normalize();

            var axis = _moveAction.ReadValue<Vector2>();
            var move = (forward * axis.y + right * axis.x) * 5.0f;
            transform.Translate(move * Time.deltaTime);
        }
    }
}
