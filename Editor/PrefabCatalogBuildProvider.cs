// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using Ukai.Internals;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Object = UnityEngine.Object;
#if UNITY_6000_0_OR_NEWER
// Build profiles, which carry their own scripting define symbols, exist since Unity 6.
using UnityEditor.Build.Profile;
#endif

namespace Ukai.Editor
{
    /// <summary>
    /// Adds the prefab catalogs to the preloaded assets while building a player that compiles the Ukai assembly.
    /// </summary>
    /// <remarks>
    /// Why not inject a component referencing the catalogs into the first scene with <c>IProcessSceneWithReport</c>:
    /// an incremental build reuses the processed scene without calling the callback, so a release build that follows
    /// a Ukai build packs the catalogs.
    /// </remarks>
    internal sealed class PrefabCatalogBuildProvider : BuildPlayerProcessor, IPostprocessBuildWithReport
    {
        private const string CscRspPath = "Assets/csc.rsp";
        private static readonly char[] s_optionSeparators = { ' ', '\t', '\r', '\n' };
        private static readonly string[] s_defineOptionPrefixes = { "-define:", "/define:", "-d:", "/d:" };
        private static readonly char[] s_symbolSeparators = { ';', ',' };

        /// <inheritdoc cref="IPostprocessBuildWithReport.callbackOrder"/>
        public override int callbackOrder => 0;

        /// <inheritdoc/>
        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            // A failed build skips OnPostprocessBuild and leaves the catalogs in the preloaded assets, so every build
            // removes them first.
            RemoveCatalogs();
            if (CompilesUkai(buildPlayerContext.BuildPlayerOptions))
            {
                AddCatalogs();
            }
        }

        /// <inheritdoc/>
        public void OnPostprocessBuild(BuildReport report)
        {
            RemoveCatalogs();
        }

        /// <summary>
        /// Evaluates the define constraints of Ukai.asmdef against the symbols of the player build.
        /// </summary>
        /// <remarks>
        /// Why not test whether the build compiled Ukai.dll: the player scripts compile after this callback.
        /// </remarks>
        private static bool CompilesUkai(BuildPlayerOptions options)
        {
            if ((options.options & BuildOptions.IncludeTestAssemblies) != 0)
            {
                return true;
            }

            var defines = new HashSet<string>(options.extraScriptingDefines ?? Array.Empty<string>());
            var namedBuildTarget = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(options.target));
            defines.UnionWith(PlayerSettings.GetScriptingDefineSymbols(namedBuildTarget).Split(';'));
#if UNITY_6000_0_OR_NEWER
            var buildProfile = BuildProfile.GetActiveBuildProfile();
            if (buildProfile != null)
            {
                defines.UnionWith(buildProfile.scriptingDefines);
            }
#endif
            AddCscRspDefines(defines);
            return defines.Contains("ENABLE_CYBERAGENT_UKAI");
        }

        /// <summary>
        /// Adds the symbols that the <c>-define:</c> options in <c>Assets/csc.rsp</c> define.
        /// </summary>
        /// <remarks>
        /// Why not read a csc.rsp in an asmdef folder: the Ukai.asmdef folder has none, and another assembly's
        /// csc.rsp does not reach Ukai.asmdef's define constraints.
        /// </remarks>
        private static void AddCscRspDefines(HashSet<string> defines)
        {
            if (!File.Exists(CscRspPath))
            {
                return;
            }

            foreach (var option in File.ReadAllText(CscRspPath).Split(s_optionSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                foreach (var prefix in s_defineOptionPrefixes)
                {
                    if (option.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        defines.UnionWith(option.Substring(prefix.Length).Split(s_symbolSeparators));
                        break;
                    }
                }
            }
        }

        private static void AddCatalogs()
        {
            var preloadedAssets = new List<Object>(PlayerSettings.GetPreloadedAssets());
            foreach (var path in PrefabCatalogs.AssetPaths)
            {
                var catalog = AssetDatabase.LoadMainAssetAtPath(path);
                if (catalog == null)
                {
                    throw new BuildFailedException($"Prefab catalog not found: {path}");
                }

                preloadedAssets.Add(catalog);
            }

            PlayerSettings.SetPreloadedAssets(preloadedAssets.ToArray());
        }

        private static void RemoveCatalogs()
        {
            var preloadedAssets = new List<Object>(PlayerSettings.GetPreloadedAssets());
            var removed = preloadedAssets.RemoveAll(x => x is PrefabCatalog);
            if (removed > 0)
            {
                PlayerSettings.SetPreloadedAssets(preloadedAssets.ToArray());
            }
        }
    }
}
