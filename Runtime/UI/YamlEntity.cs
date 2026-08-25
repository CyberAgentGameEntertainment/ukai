// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using Ukai.Datastore;
using UnityEngine.UI;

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

        /// <summary>
        /// Resolves the entity list for a dialog's YamlFile dropdown from its (optional) Source dropdown,
        /// falling back to <see cref="YamlFileSource.MyDevice"/> when the dialog has no Source dropdown.
        /// </summary>
        internal static List<YamlEntity> Resolve(Dropdown? sourceDropdown, List<YamlEntity>? testEntities,
            Config config)
        {
            var source = sourceDropdown != null ? (YamlFileSource)sourceDropdown.value : YamlFileSource.MyDevice;
            return source == YamlFileSource.Download
                ? ReadAllDownloaded(Config.BaseDirectory, config)
                : testEntities ?? ReadAll(config.DirectoryPath, config);
        }

        internal static List<YamlEntity> ReadAll(string directoryPath, Config config)
        {
            var entities = new List<YamlEntity>();
            if (!Directory.Exists(directoryPath))
                return entities;

            var files = Directory.GetFiles(directoryPath);
            // Descending: comparison arguments reversed on purpose.
            Array.Sort(files, (a, b) => Comparer<string>.Default.Compare(b, a));
            foreach (var file in files)
            {
                if (file.EndsWith(".yaml"))
                {
                    entities.Add(new YamlEntity(file, Config.GetMetadataPath(file), config));
                }
            }

            return entities;
        }

        /// <summary>
        /// Reads capture data from every subdirectory of <paramref name="baseDirectory"/> except
        /// <see cref="Config.MyDeviceDirectoryName"/> (i.e. downloaded data, one subdirectory per source device),
        /// merged and ordered by filename descending.
        /// </summary>
        internal static List<YamlEntity> ReadAllDownloaded(string baseDirectory, Config config)
        {
            var entities = new List<YamlEntity>();
            if (!Directory.Exists(baseDirectory))
                return entities;

            foreach (var directory in Directory.GetDirectories(baseDirectory))
            {
                if (Path.GetFileName(directory) != Config.MyDeviceDirectoryName)
                {
                    entities.AddRange(ReadAll(directory, config));
                }
            }

            // Descending: comparison arguments reversed on purpose.
            entities.Sort((a, b) => Comparer<string>.Default.Compare(
                Path.GetFileName(b.YamlFilePath), Path.GetFileName(a.YamlFilePath)));
            return entities;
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
