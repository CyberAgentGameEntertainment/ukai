// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using UnityEngine;

namespace Ukai.Internals
{
    /// <summary>
    /// Prefabs looked up by name.
    /// </summary>
    internal sealed class PrefabCatalog : ScriptableObject
    {
        [field: SerializeField]
        internal GameObject[] Prefabs { get; set; } = Array.Empty<GameObject>();

        /// <summary>
        /// Returns the prefab named <paramref name="prefabName"/>.
        /// </summary>
        /// <exception cref="ArgumentException">No prefab has the name.</exception>
        internal GameObject Get(string prefabName)
        {
            // A linear search, not a Dictionary: a catalog holds a few dozen prefabs, and a Dictionary would have to
            // be rebuilt after deserialization.
            foreach (var prefab in Prefabs)
            {
                if (prefab.name == prefabName)
                {
                    return prefab;
                }
            }

            throw new ArgumentException($"Prefab not found in {name}: {prefabName}");
        }
    }
}
