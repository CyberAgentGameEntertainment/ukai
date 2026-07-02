// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using TestHelper.UI.ScreenshotFilenameStrategies;
using Ukai.Components;
using Ukai.Datastore;
using Ukai.Internals.Serialization;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using Ukai.UI;
using Ukai.Visualizers;
using TestHelper.UI;
using TestHelper.UI.Strategies;
using TestHelper.UI.Visualizers;
using UnityEngine;
using VYaml.Annotations;
using VYaml.Serialization;

namespace Ukai
{
    /// <summary>
    /// Configuration class for capturing and replaying.
    /// </summary>
    public sealed class Config
    {
        private const string YamlExtension = ".yaml";
        private const string MetaExtension = ".meta";
        private const string ScreenshotPrefix = "Capture";

        [SuppressMessage("ReSharper", "InconsistentNaming")]
        private string _filePath;

        private YamlSerializerOptions? _serializerOptions;

        private static string? s_baseDirectory;
        private static string? s_yamlDirectory;

        internal static string BaseDirectory
        {
            get => s_baseDirectory ??= Internals.CommandLineArgs.GetBaseDirectory();
            set
            {
                s_baseDirectory = value;
                s_yamlDirectory = null;
            }
        }

        internal static string YamlDirectory
        {
            get => s_yamlDirectory ??= Path.Combine(BaseDirectory, "MyDevice");
            set => s_yamlDirectory = value;
        }

        // --- Capture properties ---

        /// <summary>
        /// Capture data file path to output.
        /// Default is <see cref="Application.persistentDataPath"/> + "/Ukai/MyDevice/" + created timestamp + ".yaml".
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/>.
        /// </remarks>
        public string OutputPath
        {
            get => _filePath;
            set => _filePath = value;
        }

        /// <summary>
        /// Take screenshot for each action.
        /// </summary>
        /// <remarks>
        /// This property is for the background channel, so it is not displayed in the <c>CaptureDialog</c>.
        /// </remarks>
        public bool TakeScreenshot { get; set; } = true;

        /// <summary>
        /// Save screenshot scale factor (percent).
        /// </summary>
        public int ScreenshotScalePercent { get; set; } = 100;

        /// <summary>
        /// Show the <see cref="CapturingWindow"/> during capture.
        /// </summary>
        /// <remarks>
        /// This property is for the background channel, so it is not displayed in the <c>CaptureDialog</c>.
        /// </remarks>
        public bool ShowCapturingWindow { get; set; } = true;

        /// <summary>
        /// Channel identifier for multichannel capture.
        /// Each channel writes to an independent file. Default is 0.
        /// </summary>
        /// <remarks>
        /// This property is for the background channel, so it is not displayed in the <c>CaptureDialog</c>.
        /// </remarks>
        public int Channel { get; set; }

        internal string OutputDirectory => Path.GetDirectoryName(OutputPath) ?? string.Empty;

        internal readonly IScreenshotFilenameStrategy ScreenshotFilenameStrategy =
            new CounterBasedStrategy(ScreenshotPrefix);

        // --- Replay properties ---

        /// <summary>
        /// Directory path of YAML files.
        /// Default is <see cref="Application.persistentDataPath"/> + "/Ukai/MyDevice/".
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="ReplayDialog"/>.
        /// </remarks>
        public string DirectoryPath { get; set; }

        /// <summary>
        /// YAML file path to replay.
        /// </summary>
        public string FilePath
        {
            get => _filePath;
            set => _filePath = value;
        }

        /// <summary>
        /// Action delay mode.
        /// </summary>
        public DelayMode DelayMode { get; set; } = DelayMode.NoDelay;

        /// <summary>
        /// Timeout polling in <see cref="GameObjectFinder"/>.
        /// </summary>
        public float TimeoutSeconds { get; set; } = 10.0f;

        /// <summary>
        /// Output log <c>Exception</c> occurs if true.
        /// This property only has effect when <see cref="ShowActionSequenceWindow"/> is enabled.
        /// </summary>
        public bool LogException { get; set; }

        /// <summary>
        /// Output verbose log in <see cref="GameObjectFinder"/> if true.
        /// </summary>
        public bool Verbose { get; set; }

        /// <summary>
        /// Show visual indicators in <see cref="GameObjectFinder"/> if true.
        /// </summary>
        public bool Visualiser { get; set; }

        /// <summary>
        /// Fast-replay the early <see cref="FastReplayPercent"/>% <see cref="FastReplayTimeScale"/>x speed if true.
        /// </summary>
        public bool FastReplay { get; set; }

        /// <summary>
        /// Fast-replay period percentage.
        /// </summary>
        public int FastReplayPercent { get; set; } = 90;

        /// <summary>
        /// Fast-replay action count calculated from <see cref="FastReplayPercent"/>.
        /// </summary>
        internal int FastReplayActionCount { get; set; }

        /// <summary>
        /// Fast-replay timescale, set to <see cref="Time.timeScale"/>.
        /// </summary>
        public int FastReplayTimeScale { get; set; } = 2;

        /// <summary>
        /// Game-title oriented custom properties.
        /// <list type="bullet">
        ///   <item>key (string): Display label of property. </item>
        ///   <item>value (Type, object): Type and default-value of property. Supported types are <c>bool</c> and <c>string</c>.</item>
        /// </list>
        /// </summary>
        public Dictionary<string, (Type, object)> CustomProperties { get; set; } = new();

        /// <summary>
        /// Verbose logger used in <c>ReplayableAction</c>, <c>GameObjectFinder</c>, and <c>Operator</c> instance.
        /// If omitted, uses <see cref="Debug.unityLogger"/>.
        /// </summary>
        [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global")]
        public ILogger? Logger { get; set; }

        /// <summary>
        /// Take screenshot in replay operation set if you need.
        /// </summary>
        public ScreenshotOptions? ScreenshotOptions { get; set; } = null;

        /// <summary>
        /// Show the <see cref="ActionSequenceWindow"/> during replay.
        /// </summary>
        /// <remarks>
        /// This property is for the automated run, so it is not displayed in the <c>ReplayDialog</c>.
        /// </remarks>
        public bool ShowActionSequenceWindow { get; set; } = true;

        /// <summary>
        /// Number of actions to read forward and displaying icons in <see cref="ActionSequenceWindow"/>.
        /// </summary>
        public int ReadForwardQueueSize { get; set; } = 6;

        /// <summary>
        /// Function to return game-title specific custom action icon.
        /// Icons are displayed in <see cref="ActionSequenceWindow"/>.
        /// <p/>
        /// Parameters:
        /// <list type="bullet">
        ///   <item>string: Primary key that name of action class or structure.</item>
        ///   <item>string: Secondary key, e.g., name of operation target <c>GameObject</c>, can be null.</item>
        /// </list>
        /// <p/>
        /// Returns: Action icon <c>GameObject</c>. If returns null, default icon will be used.
        /// </summary>
        public Func<string, string?, GameObject?> GetCustomIcon { get; set; } = (_, _) => null;

        #region GameObjectFinder strategies

        /// <summary>
        /// Function used in <see cref="GameObjectFinder"/> instance.
        /// If omitted, uses <see cref="DefaultScreenPointStrategy.GetScreenPoint"/>.
        /// </summary>
        [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global")]
        public Func<GameObject, Vector2>? FinderGetScreenPoint { get; set; }

        /// <summary>
        /// Function used in <see cref="GameObjectFinder"/> instance.
        /// If omitted, uses <see cref="DefaultComponentInteractableStrategy.IsInteractable"/>.
        /// </summary>
        [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global")]
        public Func<Component, bool>? FinderIsInteractable { get; set; }

        /// <summary>
        /// Visualiser used in <see cref="GameObjectFinder"/> and any <c>Operator</c> instance.
        /// If omitted, uses <see cref="DefaultDebugVisualizer"/>.
        /// </summary>
        [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global")]
        public IVisualizer? UguiVisualizer { get; set; }

        /// <summary>
        /// Visualizer for <see cref="MovementReplayer"/>.
        /// If omitted, uses <see cref="DebugMovementVisualizer"/>.
        /// </summary>
        [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global")]
        public IMovementVisualizer? MovementVisualizer { get; set; }

        #endregion

        // --- Shared properties ---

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
        /// <remarks>
        /// This callback is kept as a public API for backend integration use cases.
        /// As of this version, no UI component calls it — reconsider exposing it from the UI when a backend implementation is added.
        /// </remarks>
        public Func<Config, Awaitable>? UploadCaptureDataAsync { get; set; }

        /// <summary>
        /// <see cref="Canvas.sortingOrder"/> of <see cref="CapturingWindow"/>, <see cref="ActionSequenceWindow"/>, and visual indicators.
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/> and <see cref="ReplayDialog"/>.
        /// </remarks>
        public int CanvasSortingOrder { get; set; } = 10000;

        public string MetadataPath => GetMetadataPath(_filePath);

        internal static Func<string, string> GetMetadataPath { get; set; } = (yamlPath) => Path.Combine(
            Path.GetDirectoryName(yamlPath) ?? string.Empty,
            Path.GetFileNameWithoutExtension(yamlPath) + MetaExtension);

        public string ScreenshotDirectory =>
            Path.Combine(Path.GetDirectoryName(_filePath) ?? string.Empty, Path.GetFileNameWithoutExtension(_filePath));

        /// <summary>
        /// Default constructor.
        /// </summary>
        public Config()
        {
            _filePath = Path.Combine(YamlDirectory, $"{DateTime.Now:yyyyMMddHHmmssfff}{YamlExtension}");
            DirectoryPath = YamlDirectory;
        }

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
