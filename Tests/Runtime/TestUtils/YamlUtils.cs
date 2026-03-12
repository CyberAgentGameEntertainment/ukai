// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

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

            using var reader = new StreamReader(path, Encoding.UTF8);
            string readingActionName = null;

            while (true)
            {
                var line = await reader.ReadLineAsync();
                if (line == null)
                {
                    if (actionNames.Contains(readingActionName) && currentEntry.Length > 0)
                    {
                        result.Add(currentEntry.ToString());
                    }

                    break;
                }

                if (line.StartsWith("---"))
                {
                    continue;
                }

                if (line.StartsWith("!"))
                {
                    if (actionNames.Contains(readingActionName) && currentEntry.Length > 0)
                    {
                        result.Add(currentEntry.ToString());
                    }

                    currentEntry.Clear();
                    readingActionName = line[1..];
                }

                if (actionNames.Contains(readingActionName))
                {
                    currentEntry.AppendLine(line);
                }
            }

            return result;
        }
    }
}
