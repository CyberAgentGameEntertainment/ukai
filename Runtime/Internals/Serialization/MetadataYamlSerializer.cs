// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using Ukai.Datastore;

namespace Ukai.Internals.Serialization
{
    /// <summary>
    /// Converts <see cref="Metadata"/> to/from YAML using Ukai's default serializer conventions,
    /// independent of a <see cref="Config"/> instance.
    /// </summary>
    internal static class MetadataYamlSerializer
    {
        internal static string Serialize(Metadata metadata) => null!;

        internal static Metadata Deserialize(string yaml) => null!;
    }
}
