// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Ukai.Internals
{
    /// <summary>
    /// Locates the prefab catalogs.
    /// In a player build, the catalogs are preloaded assets that the Editor adds only to builds that compile Ukai.
    /// </summary>
    /// <remarks>
    /// Why not Resources: a package's Resources folder is packed into every player build, including release builds.
    /// </remarks>
    internal static class PrefabCatalogs
    {
        internal const string UiAssetPath = "Packages/jp.co.cyberagent.ukai/RuntimeAssets/UiPrefabCatalog.asset";

        internal const string VisualizerAssetPath =
            "Packages/jp.co.cyberagent.ukai/RuntimeAssets/VisualizerPrefabCatalog.asset";

        internal static readonly string[] AssetPaths = { UiAssetPath, VisualizerAssetPath };

        private static PrefabCatalog? s_ui;
        private static PrefabCatalog? s_visualizer;

        /// <summary>
        /// Prefabs shared across the capture and replay overlay UI.
        /// </summary>
        internal static PrefabCatalog Ui => s_ui != null ? s_ui : s_ui = Load(UiAssetPath);

        /// <summary>
        /// Prefabs used only by <see cref="Visualizers.DebugMovementVisualizer"/>.
        /// </summary>
        internal static PrefabCatalog Visualizer =>
            s_visualizer != null ? s_visualizer : s_visualizer = Load(VisualizerAssetPath);

        private static PrefabCatalog Load(string assetPath)
        {
#if UNITY_EDITOR
            // Why not FindObjectsOfTypeAll in the Editor too: the Editor does not load preloaded assets, and the
            // Editor adds the catalogs to them only while building a player.
            var catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(assetPath);
#else
            PrefabCatalog? catalog = null;
            var assetName = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            foreach (var candidate in Resources.FindObjectsOfTypeAll<PrefabCatalog>())
            {
                if (candidate.name == assetName)
                {
                    catalog = candidate;
                    break;
                }
            }
#endif
            return catalog != null
                ? catalog
                : throw new InvalidOperationException($"{nameof(PrefabCatalog)} is not found: {assetPath}");
        }
    }
}
