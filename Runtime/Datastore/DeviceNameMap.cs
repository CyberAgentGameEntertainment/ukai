// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Ukai.Datastore
{
    /// <summary>
    /// Reads and writes the local <c>DeviceNameMap.tsv</c> file
    /// (device-unique-identifier to device-name mapping), tolerating malformed lines.
    /// </summary>
    internal sealed class DeviceNameMap
    {
        internal static string DefaultPath => Path.Combine(Config.BaseDirectory, "DeviceNameMap.tsv");

        internal IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> Entries { get; }

        internal DeviceNameMap(IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> entries)
        {
            Entries = entries;
        }

        internal static DeviceNameMap Load(string path) =>
            File.Exists(path) ? Parse(File.ReadAllText(path)) : new DeviceNameMap(Array.Empty<(string, string)>());

        internal static DeviceNameMap Parse(string tsvContent)
        {
            var entries = new List<(string, string)>();
            foreach (var line in tsvContent.Split('\n'))
            {
                var columns = line.Split('\t');
                if (columns.Length != 2 || string.IsNullOrEmpty(columns[0]))
                {
                    continue;
                }

                entries.Add((columns[0], columns[1]));
            }

            return new DeviceNameMap(entries);
        }

        internal void Save(string path)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, ToTsv());
        }

        internal string ToTsv()
        {
            var builder = new StringBuilder();
            foreach (var (deviceUniqueIdentifier, deviceName) in Entries)
            {
                builder.Append(deviceUniqueIdentifier).Append('\t').Append(deviceName).Append('\n');
            }

            return builder.ToString();
        }
    }
}
