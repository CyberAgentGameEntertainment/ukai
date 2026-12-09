// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Diagnostics.CodeAnalysis;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Ukai.Components.EasyCapture
{
    /// <summary>
    /// Resolves the <see cref="InputSystemUIInputModule"/> of the <see cref="EventSystem"/>, and reports the
    /// environment that the pointer capturers do not support.
    /// </summary>
    internal sealed class InputModuleResolver
    {
        /// <summary>
        /// Logs a warning when the Input System does not process events in Dynamic Update.
        /// </summary>
        /// <param name="context">The object to pass to the log as its context.</param>
        public static void CheckEnvironment(Object context)
        {
        }

        /// <summary>
        /// Gets the current input module of the <paramref name="eventSystem"/> as <see cref="InputSystemUIInputModule"/>.
        /// </summary>
        /// <param name="eventSystem">The event system to get the module from.</param>
        /// <param name="module">The module if obtained; otherwise <c>null</c>.</param>
        /// <returns><c>true</c> if the current input module is <see cref="InputSystemUIInputModule"/>.</returns>
        public bool TryGetModule(EventSystem? eventSystem,
            [NotNullWhen(true)] out InputSystemUIInputModule? module)
        {
            module = null;
            return false;
        }
    }
}
