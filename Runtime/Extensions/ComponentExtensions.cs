// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Diagnostics.CodeAnalysis;
using UnityEngine;

namespace Ukai.Extensions
{
    internal static class ComponentExtensions
    {
        /// <summary>
        /// Attempts to find a component of type T in the children of the specified Component's GameObject.
        /// </summary>
        /// <typeparam name="T">The type of the component to search for.</typeparam>
        /// <param name="thisComponent">The Component whose GameObject to search within.</param>
        /// <param name="component">The output parameter that will hold the found component, if any.</param>
        /// <param name="includeInactive">Specifies whether to include inactive GameObjects in the search.</param>
        /// <returns>True if a component of type T is found in the children; otherwise, false.</returns>
        public static bool TryGetComponentInChildren<T>(this Component thisComponent,
            [NotNullWhen(true)] out T? component, bool includeInactive = false) where T : Component
        {
            return thisComponent.gameObject.TryGetComponentInChildren(out component, includeInactive);
        }

        /// <inheritdoc cref="GameObjectExtensions.GetComponentInChildrenByName{T}"/>
        public static T GetComponentInChildrenByName<T>(this Component thisComponent, string name,
            bool includeInactive = false) where T : Component
        {
            return thisComponent.gameObject.GetComponentInChildrenByName<T>(name, includeInactive);
        }
    }
}
