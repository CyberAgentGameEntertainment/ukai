// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Ukai.Internals
{
    /// <summary>
    /// Manage command line arguments for Ukai.
    /// </summary>
    public static class CommandLineArgs
    {
        private static Dictionary<string, string> DictionaryFromCommandLineArgs(string[] args)
        {
            var result = new Dictionary<string, string>();
            for (var i = 0; i < args.Length; i++)
            {
                if (!args[i].StartsWith("-"))
                {
                    continue;
                }

                var key = args[i];
                var value = string.Empty;
                if (i + 1 < args.Length && !args[i + 1].StartsWith("-"))
                {
                    value = args[i + 1];
                    i++;
                }

                result[key] = value;
            }

            return result;
        }

        /// <summary>
        /// Base directory path for Ukai data.
        /// Returns <c>Application.persistentDataPath</c> + "/Ukai" if not specified.
        /// </summary>
        /// <param name="args">Command line arguments. Uses <see cref="Environment.GetCommandLineArgs"/> if null.</param>
        public static string GetBaseDirectory(string[]? args = null)
        {
            const string BaseDirectoryKey = "-ukaiBaseDirectory";

            try
            {
                args = args ?? Environment.GetCommandLineArgs();
                return DictionaryFromCommandLineArgs(args)[BaseDirectoryKey];
            }
            catch (KeyNotFoundException)
            {
                return Path.Combine(Application.persistentDataPath, "Ukai");
            }
        }
    }
}
