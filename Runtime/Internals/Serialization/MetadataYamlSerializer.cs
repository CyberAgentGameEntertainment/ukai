// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Text;
using Ukai.Datastore;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    /// <summary>
    /// Converts <see cref="Metadata"/> to/from YAML using Ukai's default serializer conventions,
    /// independent of a <see cref="Config"/> instance.
    /// </summary>
    internal static class MetadataYamlSerializer
    {
        private static readonly YamlSerializerOptions Options =
            SerializerOptionsFactory.Create(SerializerOptionsFactory.DefaultReplayableTypes);

        internal static string Serialize(Metadata metadata)
        {
            var memory = YamlSerializer.Serialize(metadata, Options);
            return Encoding.UTF8.GetString(memory.Span);
        }

        internal static Metadata Deserialize(string yaml)
        {
            var bytes = Encoding.UTF8.GetBytes(yaml);
            return YamlSerializer.Deserialize<Metadata>(bytes, Options);
        }
    }
}
