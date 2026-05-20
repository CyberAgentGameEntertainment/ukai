// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using Ukai.Datastore;
using Ukai.Internals.Serialization;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using Ukai.UI;
using UnityEngine;
using VYaml.Annotations;
using VYaml.Serialization;

namespace Ukai
{
    /// <summary>
    /// Base configuration class for capturing and replaying.
    /// </summary>
    /// <seealso cref="CaptureConfig"/>
    /// <seealso cref="ReplayConfig"/>
    public abstract class Config
    {
        protected const string YamlExtension = ".yaml";
        protected const string MetaExtension = ".meta";

        [SuppressMessage("ReSharper", "InconsistentNaming")]
        protected string _filePath;

        private YamlSerializerOptions _serializerOptions;

        /// <summary>
        /// List of supported <see cref="IReplayableAction"/> and <see cref="IReplayableObject"/> types.
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/> and <see cref="ReplayDialog"/>.
        /// </remarks>
        public List<Type> ReplayableTypes { get; } = new()
        {
            // built-in actions
            typeof(ClickAction),
            typeof(ClickAndHoldAction),
            typeof(DragAction),
            typeof(InitializeAction),
            typeof(MoveAction),
            typeof(NoteAction),
            typeof(SceneActivatedAction),
            typeof(SceneLoadedAction),
            typeof(SwipeAction),
            typeof(TextInputAction),
            typeof(ToggleAction),
            typeof(TransformAction),
            typeof(VerifyActiveSceneAction),

            // built-in objects
            typeof(ReplayableButton),
            typeof(ReplayableObject),
            typeof(ReplayableToggle),

            // metadata of capture data
            typeof(Metadata),
        };

        /// <summary>
        /// Function to upload yaml, metadata, and screenshots to the backend.
        /// </summary>
        public Func<Config, Awaitable> UploadCaptureDataAsync { get; set; }

        /// <summary>
        /// <see cref="Canvas.sortingOrder"/> of <see cref="CapturingWindow"/>, <see cref="ActionSequenceWindow"/>, and visual indicators.
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/> and <see cref="ReplayDialog"/>.
        /// </remarks>
        public int CanvasSortingOrder { get; set; } = 10000;

        private static string s_baseDirectory;
        private static string s_yamlDirectory;

        protected static string BaseDirectory
        {
            get => s_baseDirectory ??= Internals.CommandLineArgs.GetBaseDirectory();
            set
            {
                s_baseDirectory = value;
                // YamlDirectory must recompute from the new BaseDirectory
                s_yamlDirectory = null;
            }
        }

        protected static string YamlDirectory
        {
            get => s_yamlDirectory ??= Path.Combine(BaseDirectory, "MyDevice");
            set => s_yamlDirectory = value;
        }

        public string MetadataPath => GetMetadataPath(_filePath);

        internal static Func<string, string> GetMetadataPath { get; set; } = (yamlPath) => Path.Combine(
            Path.GetDirectoryName(yamlPath) ?? string.Empty,
            Path.GetFileNameWithoutExtension(yamlPath) + MetaExtension);

        public string ScreenshotDirectory =>
            Path.Combine(Path.GetDirectoryName(_filePath) ?? string.Empty, Path.GetFileNameWithoutExtension(_filePath));

        internal YamlSerializerOptions GetOrCreateSerializerOptions()
        {
            if (_serializerOptions != null)
                return _serializerOptions;

            var tagToType = new Dictionary<string, Type>(ReplayableTypes.Count);
            foreach (var type in ReplayableTypes)
                tagToType["!" + type.Name] = type;

            var actionFmt = new PolymorphicUnionFormatter<IReplayableAction>(tagToType);
            var objectFmt = new PolymorphicUnionFormatter<IReplayableObject>(tagToType);
            var resolver = CompositeResolver.Create(new IYamlFormatterResolver[]
            {
                new UkaiResolver(actionFmt, objectFmt),
                UnityResolver.Instance,
                StandardResolver.Instance,
            });

            _serializerOptions = new YamlSerializerOptions
            {
                Resolver = resolver,
                NamingConvention = NamingConvention.LowerCamelCase,
            };
            return _serializerOptions;
        }

        internal byte[] SerializeToBytes<T>(T value)
            => YamlSerializer.Serialize(value, GetOrCreateSerializerOptions()).ToArray();

        internal string SerializeToString<T>(T value)
        {
            var memory = YamlSerializer.Serialize(value, GetOrCreateSerializerOptions());
            return Encoding.UTF8.GetString(memory.Span);
        }

        internal T DeserializeFromString<T>(string yaml)
        {
            var bytes = Encoding.UTF8.GetBytes(yaml);
            return YamlSerializer.Deserialize<T>(bytes, GetOrCreateSerializerOptions());
        }
    }
}
