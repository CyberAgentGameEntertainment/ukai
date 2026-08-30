// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEditor;
using UnityEngine;

namespace Ukai.Editor.UI
{
    /// <summary>
    /// Loads package prefabs for Editor-mode prefab consistency tests.
    /// </summary>
    internal static class PrefabAssets
    {
        internal static GameObject Load(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Packages/jp.co.cyberagent.ukai/Resources/jp.co.cyberagent.ukai/Prefabs/{name}.prefab");
    }
}
