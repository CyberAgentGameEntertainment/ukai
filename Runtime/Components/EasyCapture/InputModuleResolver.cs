// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Diagnostics.CodeAnalysis;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace Ukai.Components.EasyCapture
{
    /// <summary>
    /// Resolves the <see cref="InputSystemUIInputModule"/> of the <see cref="EventSystem"/>, and reports the
    /// environment that the pointer capturers do not support.
    /// </summary>
    internal sealed class InputModuleResolver
    {
        // Consecutive calls without a module before logging an error, so that the short gap while scenes
        // switch their EventSystem is not reported.
        private const int NullCountToLogError = 300;

        private int _nullCount;
        private BaseInputModule? _loggedModule;

        /// <summary>
        /// Logs a warning when the Input System does not process events in Dynamic Update.
        /// </summary>
        /// <param name="context">The object to pass to the log as its context.</param>
        public static void CheckEnvironment(Object context)
        {
            var updateMode = InputSystem.settings.updateMode;
            if (updateMode != InputSettings.UpdateMode.ProcessEventsInDynamicUpdate)
            {
                Debug.LogWarning($"Ukai: Input System update mode is {updateMode.ToString()}. " +
                                 "Pointer capture needs ProcessEventsInDynamicUpdate to detect presses in the right frame.",
                    context);
            }
        }

        /// <summary>
        /// Gets the current input module of the <paramref name="eventSystem"/> as <see cref="InputSystemUIInputModule"/>.
        /// </summary>
        /// <param name="eventSystem">The event system to get the module from.</param>
        /// <param name="module">The module if obtained; otherwise <c>null</c>.</param>
        /// <returns><c>true</c> if the current input module is <see cref="InputSystemUIInputModule"/>.</returns>
        public bool TryGetModule([NotNullWhen(true)] EventSystem? eventSystem,
            [NotNullWhen(true)] out InputSystemUIInputModule? module)
        {
            module = null;
            // Not `eventSystem?.currentInputModule`: `?.` skips Unity's destroyed-object check.
            var currentModule = eventSystem != null ? eventSystem.currentInputModule : null;
            if (currentModule == null)
            {
                _loggedModule = null;
                // Stop counting at the threshold so that the counter never overflows.
                if (_nullCount < NullCountToLogError && ++_nullCount == NullCountToLogError &&
                    !IsEventSystemDisabled(eventSystem))
                {
                    Debug.LogError(
                        $"Ukai: No EventSystem or input module found for {NullCountToLogError.ToString()} frames. " +
                        "Pointer capture is not working.");
                }

                return false;
            }

            _nullCount = 0;
            if (currentModule is InputSystemUIInputModule inputSystemModule)
            {
                _loggedModule = null;
                module = inputSystemModule;
                return true;
            }

            if (currentModule != _loggedModule)
            {
                _loggedModule = currentModule;
                Debug.LogError($"Ukai: The EventSystem uses {currentModule.GetType().Name}. " +
                               $"Pointer capture requires {nameof(InputSystemUIInputModule)}.", currentModule);
            }

            return false;
        }

        // A game disables its EventSystem to block input, e.g., during a scene transition; that is no setup
        // error. EventSystem.current is null meanwhile, so the scene is searched for the disabled one.
        private static bool IsEventSystemDisabled(EventSystem? eventSystem) =>
            eventSystem == null && EventSystem.current == null &&
            Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) != null;
    }
}
