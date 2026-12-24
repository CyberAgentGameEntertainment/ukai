// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.IO;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Ukai.Editor
{
    /// <summary>
    /// Menu items that copy the agent skills bundled with this package into the project.
    /// </summary>
    internal static class SkillInstaller
    {
        private const string MenuRoot = "Window/Ukai/Add Agent Skills to Project/";

        // Why not the skills directory path as the item name: Unity splits a menu path into submenus at every "/".
        [MenuItem(MenuRoot + "Codex and others (.agents)")]
        private static void AddIntoAgents() => AddSkills(".agents/skills");

        [MenuItem(MenuRoot + "Claude Code (.claude)")]
        private static void AddIntoClaude() => AddSkills(".claude/skills");

        private static void AddSkills(string skillsDirectory)
        {
            // Why not a path under Packages/: an embedded, a local, and a cached package each live in a different
            // folder, and only the Package Manager knows which one.
            var package = PackageInfo.FindForAssembly(typeof(SkillInstaller).Assembly);
            var destination = Path.GetFullPath(Path.Combine(Application.dataPath, "..", skillsDirectory));
            CopyDirectory(Path.Combine(package.resolvedPath, "Skills~"), destination);
            Debug.Log($"Added Ukai skills to {destination}");
        }

        /// <summary>
        /// Copies a directory recursively, overwriting the files that exist in the destination.
        /// </summary>
        /// <remarks>
        /// Why not delete the destination first: it holds the skills that do not come from this package.
        /// </remarks>
        internal static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            }

            foreach (var directory in Directory.GetDirectories(source))
            {
                CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
            }
        }
    }
}
