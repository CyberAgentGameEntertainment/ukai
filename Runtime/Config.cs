// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Ukai.Converters;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using Ukai.UI;
using UnityEngine;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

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

        private ISerializer _serializer;
        private IDeserializer _deserializer;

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
        /// List of type converters.
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/> and <see cref="ReplayDialog"/>.
        /// </remarks>
        public List<IYamlTypeConverter> TypeConverters { get; } = new()
        {
            // built-in converters
            new Vector2Converter(),
            new Vector3Converter(),
            new QuaternionConverter(),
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

        internal VYaml.Serialization.YamlSerializerOptions GetOrCreateSerializerOptions()
        {
            throw new NotImplementedException();
        }

        internal string SerializeToString<T>(T value)
        {
            throw new NotImplementedException();
        }

        internal T DeserializeFromString<T>(string yaml)
        {
            throw new NotImplementedException();
        }

        internal ISerializer GetOrCreateSerializer()
        {
            _serializer ??= CreateSerializer();
            return _serializer;
        }

        private ISerializer CreateSerializer()
        {
            var builder = new SerializerBuilder();

            foreach (var type in ReplayableTypes)
            {
                builder.WithTagMapping(new TagName("!" + type.Name), type);
            }

            foreach (var converter in TypeConverters)
            {
                builder.WithTypeConverter(converter);
            }

            return builder
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .Build();
        }

        public IDeserializer GetOrCreateDeserializer()
        {
            _deserializer ??= CreateDeserializer();
            return _deserializer;
        }

        private IDeserializer CreateDeserializer()
        {
            var builder = new DeserializerBuilder();

            foreach (var type in ReplayableTypes)
            {
                builder.WithTagMapping(new TagName("!" + type.Name), type);
            }

            foreach (var converter in TypeConverters)
            {
                builder.WithTypeConverter(converter);
            }

            return builder
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .Build();
        }
    }
}
