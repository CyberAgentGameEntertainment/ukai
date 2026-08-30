// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;
using UnityEngine;
using UnityEngine.Pool;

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

        /// <summary>
        /// Returns the first component of type T named <paramref name="name"/> in the children of the
        /// specified GameObject (itself included).
        /// </summary>
        /// <exception cref="InvalidOperationException">No matching component was found.</exception>
        public static T GetComponentInChildrenByName<T>(this GameObject gameObject, string name,
            bool includeInactive = false) where T : Component
        {
            var component = gameObject.FindComponentInChildrenByName<T>(name, includeInactive);
            if (component == null)
            {
                throw new InvalidOperationException(
                    $"{typeof(T).Name} named '{name}' was not found under '{gameObject.name}'.");
            }

            return component;
        }

        /// <summary>
        /// Returns the first component of type T named <paramref name="name"/> in the children of the
        /// specified GameObject (itself included), or null if not found.
        /// </summary>
        public static T? FindComponentInChildrenByName<T>(this GameObject gameObject, string name,
            bool includeInactive = false) where T : Component
        {
            var buffer = ListPool<T>.Get();
            try
            {
                buffer.Clear(); // ListPool returns cleared lists today, but GetComponentsInChildren appends since Unity 6000.5
                gameObject.GetComponentsInChildren(includeInactive, buffer);
                foreach (var candidate in buffer)
                {
                    if (candidate.name == name)
                    {
                        return candidate;
                    }
                }

                return null;
            }
            finally
            {
                ListPool<T>.Release(buffer);
            }
        }
    }
}
