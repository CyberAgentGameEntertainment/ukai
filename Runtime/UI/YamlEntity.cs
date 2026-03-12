using System.IO;
using Ukai.Datastore;

namespace Ukai.UI
{
    internal readonly struct YamlEntity
    {
        public string YamlFilePath { get; }
        public string RawMetadata { get; }
        public Metadata Metadata { get; }
        public int ActionCount => Metadata.ActionCount;
        public string DisplayName => Metadata.Title + (ActionCount > 0 ? $" ({ActionCount:N0} actions)" : "");

        public YamlEntity(string yamlFilePath, string metaFilePath, ReplayConfig config)
        {
            YamlFilePath = yamlFilePath;
            (RawMetadata, Metadata) = ReadMetadata(metaFilePath, config);
        }

        private static (string, Metadata) ReadMetadata(string metaFilePath, ReplayConfig config)
        {
            if (!File.Exists(metaFilePath))
            {
                return (
                    "No metadata",
                    new Metadata
                    {
                        Title = Path.GetFileNameWithoutExtension(metaFilePath),
                        ActionCount = 0
                    });
            }

            var raw = File.ReadAllText(metaFilePath);
            var meta = config.GetOrCreateDeserializer().Deserialize<Metadata>(raw);
            if (string.IsNullOrEmpty(meta.Title))
            {
                meta.Title = Path.GetFileNameWithoutExtension(metaFilePath);
            }

            return (raw, meta);
        }
    }
}
