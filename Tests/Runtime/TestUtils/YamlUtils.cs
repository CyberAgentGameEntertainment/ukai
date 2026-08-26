// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Cysharp.Threading.Tasks;

namespace Ukai.TestUtils
{
    public static class YamlUtils
    {
        public static async UniTask<List<string>> ReadActionFromYamlAsync(string path, params string[] actionNames)
        {
            var result = new List<string>();
            var currentEntry = new StringBuilder();
            string? readingActionName = null;

            using var reader = new StreamReader(path, Encoding.UTF8);
            string line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                if (line.StartsWith("---"))
                    continue;

                if (line.StartsWith("!"))
                {
                    FlushEntry(result, actionNames, readingActionName, currentEntry);
                    currentEntry.Clear();
                    readingActionName = line[1..];
                }

                if (actionNames.Contains(readingActionName))
                    currentEntry.AppendLine(line);
            }

            FlushEntry(result, actionNames, readingActionName, currentEntry);
            return result;
        }

        private static void FlushEntry(List<string> result, string[] actionNames, string? actionName,
            StringBuilder entry)
        {
            if (actionNames.Contains(actionName) && entry.Length > 0)
                result.Add(entry.ToString());
        }
    }
}
