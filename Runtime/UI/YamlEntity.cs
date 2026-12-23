// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using Ukai.Datastore;
using UnityEngine.UI;
using UnityEngine;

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
            (RawMetadata, Metadata) = ReadMetadata(yamlFilePath, metaFilePath, config);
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
                : testEntities ?? ReadAll(config.CaptureDataDirectory, config);
        }

        internal static List<YamlEntity> ReadAll(string directoryPath, Config config)
        {
            var entities = new List<YamlEntity>();
            if (!Directory.Exists(directoryPath))
                return entities;

            var files = Directory.GetFiles(directoryPath);
            // Descending: comparison arguments reversed on purpose.
            Array.Sort(files, (a, b) => string.CompareOrdinal(b, a));
            foreach (var file in files)
            {
                // Metadata files also end with ".yaml".
                if (file.EndsWith(".yaml") && !file.EndsWith(Config.MetaExtension))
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
            entities.Sort((a, b) => string.CompareOrdinal(
                Path.GetFileName(b.YamlFilePath), Path.GetFileName(a.YamlFilePath)));
            return entities;
        }

        private static (string, Metadata) ReadMetadata(string yamlFilePath, string metaFilePath, Config config)
        {
            // Not derived from metaFilePath: stripping its last extension leaves ".meta" in the title.
            var fallbackTitle = Path.GetFileNameWithoutExtension(yamlFilePath);
            var fallback = ("No metadata", new Metadata { Title = fallbackTitle, ActionCount = 0 });
            if (!File.Exists(metaFilePath))
            {
                return fallback;
            }

            try
            {
                var raw = File.ReadAllText(metaFilePath);
                // An empty file deserializes to null, so it is not passed to the deserializer.
                Metadata? meta = string.IsNullOrWhiteSpace(raw)
                    ? new Metadata()
                    : config.DeserializeFromString<Metadata>(raw);
                if (meta == null)
                {
                    throw new InvalidDataException("No metadata mapping.");
                }

                if (string.IsNullOrEmpty(meta.Title))
                {
                    meta.Title = fallbackTitle;
                }

                return (raw, meta);
            }
            // Not narrowed: one unreadable file must not hide every capture, whatever it throws.
            catch (Exception e)
            {
                Debug.LogError($"Failed to read the metadata file: {metaFilePath}\n{e}");
                return fallback;
            }
        }
    }
}
