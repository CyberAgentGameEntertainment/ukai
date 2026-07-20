using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        public YamlEntity(string yamlFilePath, string metaFilePath, Config config)
        {
            YamlFilePath = yamlFilePath;
            (RawMetadata, Metadata) = ReadMetadata(metaFilePath, config);
        }

        internal static List<YamlEntity> ReadAll(string directoryPath, Config config)
        {
            if (!Directory.Exists(directoryPath))
                return new List<YamlEntity>();

            return Directory.GetFiles(directoryPath)
                .Where(x => x.EndsWith(".yaml"))
                .OrderByDescending(x => x)
                .Select(x => new YamlEntity(x, Config.GetMetadataPath(x), config))
                .ToList();
        }

        /// <summary>
        /// Reads capture data from every subdirectory of <paramref name="baseDirectory"/> except "MyDevice"
        /// (i.e. downloaded data, one subdirectory per source device), merged and ordered by filename descending.
        /// </summary>
        internal static List<YamlEntity> ReadAllDownloaded(string baseDirectory, Config config)
        {
            if (!Directory.Exists(baseDirectory))
                return new List<YamlEntity>();

            return Directory.GetDirectories(baseDirectory)
                .Where(directory => Path.GetFileName(directory) != "MyDevice")
                .SelectMany(directory => ReadAll(directory, config))
                .OrderByDescending(entry => Path.GetFileName(entry.YamlFilePath))
                .ToList();
        }

        private static (string, Metadata) ReadMetadata(string metaFilePath, Config config)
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
            var meta = config.DeserializeFromString<Metadata>(raw);
            if (string.IsNullOrEmpty(meta.Title))
            {
                meta.Title = Path.GetFileNameWithoutExtension(metaFilePath);
            }

            return (raw, meta);
        }
    }
}
