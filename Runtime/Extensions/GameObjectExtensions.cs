// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Diagnostics.CodeAnalysis;
using UnityEngine;

namespace Ukai.Extensions
{
    internal static class GameObjectExtensions
    {
        /// <summary>
        /// Attempts to find a component of type T in the children of the specified GameObject.
        /// </summary>
        /// <typeparam name="T">The type of the component to search for.</typeparam>
        /// <param name="gameObject">The GameObject to search within.</param>
        /// <param name="component">The output parameter that will hold the found component, if any.</param>
        /// <param name="includeInactive">Specifies whether to include inactive GameObjects in the search.</param>
        /// <returns>True if a component of type T is found in the children; otherwise, false.</returns>
        public static bool TryGetComponentInChildren<T>(this GameObject gameObject,
            [NotNullWhen(true)] out T? component, bool includeInactive = false) where T : Component
        {
            component = gameObject.GetComponentInChildren(typeof(T), includeInactive) as T;
            return component;
        }
    }
}
