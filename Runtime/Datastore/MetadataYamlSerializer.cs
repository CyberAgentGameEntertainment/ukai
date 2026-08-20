// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Text;
using Ukai.Internals.Serialization;
using VYaml.Serialization;

namespace Ukai.Datastore
{
    /// <summary>
    /// Converts <see cref="Metadata"/> to/from YAML using Ukai's default serializer conventions,
    /// independent of a <see cref="Config"/> instance.
    /// </summary>
    /// <remarks>
    /// Public because <see cref="Backends.IBackend.SearchAsync"/> implementations deserialize
    /// <c>metadata_raw_yaml</c> rows into <see cref="Metadata"/> themselves.
    /// </remarks>
    public static class MetadataYamlSerializer
    {
        private static readonly YamlSerializerOptions Options =
            SerializerOptionsFactory.Create(SerializerOptionsFactory.DefaultReplayableTypes);

        public static string Serialize(Metadata metadata)
        {
            var memory = YamlSerializer.Serialize(metadata, Options);
            return Encoding.UTF8.GetString(memory.Span);
        }

        public static Metadata Deserialize(string yaml)
        {
            var bytes = Encoding.UTF8.GetBytes(yaml);
            return YamlSerializer.Deserialize<Metadata>(bytes, Options);
        }
    }
}
