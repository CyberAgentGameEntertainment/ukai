// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Collections.Generic;

namespace Ukai.Datastore
{
    /// <summary>
    /// Reads and writes the local <c>DeviceNameMap.tsv</c> file
    /// (device-unique-identifier to device-name mapping), tolerating malformed lines.
    /// </summary>
    internal sealed class DeviceNameMap
    {
        internal static string DefaultPath { get; } = null!;

        internal IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> Entries { get; }

        internal DeviceNameMap(IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> entries)
        {
            Entries = entries;
        }

        internal static DeviceNameMap Load(string path) => null!;

        internal static DeviceNameMap Parse(string tsvContent) => null!;

        internal void Save(string path)
        {
        }

        internal string ToTsv() => null!;
    }
}
