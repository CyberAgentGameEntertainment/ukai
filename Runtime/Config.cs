// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text;
using TestHelper.UI.ScreenshotFilenameStrategies;
using Ukai.Backends;
using Ukai.Components;
using Ukai.Internals;
using Ukai.Internals.Serialization;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using Ukai.UI;
using Ukai.VerifyStrategies;
using Ukai.Visualizers;
using TestHelper.UI;
using TestHelper.UI.Paginators;
using TestHelper.UI.Strategies;
using TestHelper.UI.Visualizers;
using UnityEngine;
using VYaml.Serialization;

namespace Ukai
{
    /// <summary>
    /// Configuration class for capturing and replaying.
    /// </summary>
    public sealed class Config
    {
        private const string YamlExtension = ".yaml";
        internal const string MetaExtension = ".meta.yaml";
        private const string ScreenshotPrefix = "Capture";
        internal const string MyDeviceDirectoryName = "MyDevice";
        internal const string CaptureTimestampFormat = "yyyyMMddHHmmssfff";

        private YamlSerializerOptions? _serializerOptions;

        private static string? s_baseDirectory;

        internal static string BaseDirectory
        {
            get => s_baseDirectory ??= CommandLineArgs.GetBaseDirectory();
            set => s_baseDirectory = value;
        }

        /// <summary>
        /// Directory downloaded capture data for <paramref name="deviceUniqueIdentifier"/> is saved under.
        /// </summary>
        internal static string GetDownloadedDeviceDirectory(string deviceUniqueIdentifier) =>
            Path.Combine(BaseDirectory, deviceUniqueIdentifier);

        /// <summary>
        /// Returns <paramref name="captureDateTime"/> formatted as <see cref="CaptureTimestampFormat"/> (no extension).
        /// </summary>
        internal static string GetCaptureFileName(DateTime captureDateTime) =>
            captureDateTime.ToString(CaptureTimestampFormat, CultureInfo.InvariantCulture);

        // --- Capture properties ---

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
        /// Hide the <see cref="CapturingWindow"/> during the frame this channel takes a screenshot,
        /// so that the screenshot shows the game screen under the window.
        /// </summary>
        /// <remarks>
        /// All <see cref="CapturingWindow"/>s on the screen disappear for that frame, the screen being shared by all channels.
        /// </remarks>
        public bool HideCapturingWindowInScreenshot { get; set; }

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

        internal readonly IScreenshotFilenameStrategy ScreenshotFilenameStrategy =
            new CounterBasedStrategy(ScreenshotPrefix);

        // --- Replay properties ---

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
        /// Drags and swipes run on unscaled time, so their speed is multiplied by it.
        /// </summary>
        public int FastReplayTimeScale { get; set; } = 2;

        /// <summary>
        /// Use <see cref="Time.timeScale"/> during replay if true: fast replay changes it,
        /// and <see cref="Ukai.DelayMode.DelayByTimestamp"/> waits the captured time differences in scaled time.
        /// If false, fast replay is disabled even when <see cref="FastReplay"/> is true,
        /// and <see cref="Ukai.DelayMode.DelayByTimestamp"/> waits in unscaled time.
        /// Default is true.
        /// </summary>
        /// <remarks>
        /// Set false for a game title that changes <see cref="Time.timeScale"/> itself, e.g., slow motion or pausing with zero,
        /// so that the replay keeps the captured timing and does not overwrite the value the game sets.
        /// </remarks>
        public bool UseTimeScale { get; set; } = true;

        /// <summary>
        /// Game-title oriented custom properties.
        /// <list type="bullet">
        ///   <item>key (string): Display label of property. </item>
        ///   <item>value (Type, object): Type and default-value of property. Supported types are <c>bool</c> and <c>string</c>.</item>
        /// </list>
        /// </summary>
        public Dictionary<string, (Type, object?)> CustomProperties { get; set; } = new();

        /// <summary>
        /// Verbose logger used in <c>ReplayableAction</c>, <c>GameObjectFinder</c>, and <c>Operator</c> instance.
        /// If omitted, uses <see cref="Debug.unityLogger"/>.
        /// </summary>
        [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global")]
        public ILogger? Logger { get; set; }

        /// <summary>
        /// Take screenshot in replay operation set if you need.
        /// </summary>
        [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global")]
        public ScreenshotOptions? ScreenshotOptions { get; set; }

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
        ///   <item>string: Secondary key, e.g., name of operation target <c>GameObject</c>, can be null. <see cref="string.Empty"/> is treated as null.</item>
        /// </list>
        /// <p/>
        /// Returns: Action icon <c>GameObject</c>. If returns null, default icon will be used.
        /// Return an instantiated <c>GameObject</c>, not a prefab asset.
        /// The returned instance is used as is, so return a new instance on each call.
        /// <p/>
        /// Must return the same result (a custom icon or null) for the same pair of keys every time,
        /// because custom action icon instances are pooled per pair of keys.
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
        /// Directory that the capture data of this device is listed from on <see cref="ReplayDialog"/> and <c>ManageDialog</c>.
        /// Default is <see cref="Application.persistentDataPath"/> + "/Ukai/MyDevice/".
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/> and <see cref="ReplayDialog"/>.
        /// </remarks>
        public string CaptureDataDirectory { get; set; } = Path.Combine(BaseDirectory, MyDeviceDirectoryName);

        /// <summary>
        /// YAML file path of the capture data: written by capture, read by replay.
        /// Default is <see cref="Application.persistentDataPath"/> + "/Ukai/MyDevice/" + created timestamp + ".yaml".
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/>.
        /// <see cref="ReplayDialog"/> and <c>ManageDialog</c> set it to the selected capture data.
        /// </remarks>
        public string FilePath { get; set; }

        /// <summary>
        /// List of supported <see cref="ReplayableAction"/> and <see cref="IReplayableObject"/> types.
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/> and <see cref="ReplayDialog"/>.
        /// </remarks>
        public List<Type> ReplayableTypes { get; } = new(SerializerOptionsFactory.DefaultReplayableTypes);

        /// <summary>
        /// Strategies that find the verify candidates and capture the verify action of the selected one.
        /// Add custom <see cref="IVerifyStrategy"/> implementations here.
        /// Default is <see cref="VerifyTextStrategy"/> only.
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/> and <see cref="ReplayDialog"/>.
        /// </remarks>
        public List<IVerifyStrategy> VerifyStrategies { get; } = new() { new VerifyTextStrategy() };

        /// <summary>
        /// Paginators used to find objects on pageable or scrollable UI components during capture and replay.
        /// Register custom <see cref="IPaginator{TComponent}"/> implementations here.
        /// Paginators are selected by exact type match of the pageable component.
        /// </summary>
        /// <remarks>
        /// During capture, the pool of the capturing channel with the lowest channel number is used for all channels,
        /// so set the same paginators on all channels' configs.
        /// This property can not set on <see cref="CaptureDialog"/> and <see cref="ReplayDialog"/>.
        /// </remarks>
        public PaginatorPool PaginatorPool { get; set; } = CreateDefaultPaginatorPool();

        internal static PaginatorPool CreateDefaultPaginatorPool() => new PaginatorPool()
            .Register<UguiScrollRectPaginator>()
            .Register<UguiScrollbarPaginator>();

        /// <summary>
        /// Backend used to upload/download/search capture data and metadata.
        /// Backend-integration UI (the upload toggle) is hidden when null; the device name dialog's
        /// Save button and the download dialog's Search/Download buttons are disabled instead, since
        /// both dialogs can be opened directly from a host menu regardless of whether a backend is
        /// configured.
        /// </summary>
        public IBackend? Backend { get; set; }

        /// <summary>
        /// Shared, in-memory tag-candidate vocabulary used by <c>AddTagDialog</c>. Defaults to the
        /// process-wide <see cref="TagCandidateCache.Shared"/> instance so the vocabulary is fetched
        /// from <see cref="Backend"/> only once per process.
        /// </summary>
        internal TagCandidateCache TagCandidates { get; set; } = TagCandidateCache.Shared;

        /// <summary>
        /// Shared, in-memory device-name map used by <c>DownloadDialog</c>, <c>ManageDialog</c>, and
        /// <c>DeviceNameDialog</c>. Defaults to the process-wide <see cref="DeviceNameMapCache.Shared"/>
        /// instance so the map is fetched from <see cref="Backend"/> only once per process.
        /// </summary>
        internal DeviceNameMapCache DeviceNames { get; set; } = DeviceNameMapCache.Shared;

        /// <summary>
        /// <see cref="Canvas.sortingOrder"/> of <see cref="CapturingWindow"/>, <see cref="ActionSequenceWindow"/>, and visual indicators.
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/> and <see cref="ReplayDialog"/>.
        /// </remarks>
        public int CanvasSortingOrder { get; set; } = 10000;

        public string MetadataPath => GetMetadataPath(FilePath);

        internal static Func<string, string> GetMetadataPath { get; set; } = (yamlPath) => Path.Combine(
            Path.GetDirectoryName(yamlPath) ?? string.Empty,
            Path.GetFileNameWithoutExtension(yamlPath) + MetaExtension);

        public string ScreenshotDirectory =>
            Path.Combine(Path.GetDirectoryName(FilePath) ?? string.Empty, Path.GetFileNameWithoutExtension(FilePath));

        /// <summary>
        /// Default constructor.
        /// </summary>
        public Config()
        {
            // DateTime.Now (banned as RS0030) is intentional here: capture file names use the device-local
            // clock so they line up with InitializeAction.CaptureDateTime, which is local time and whose
            // YAML round-trip loses DateTimeKind -- BigQueryTimestamp deliberately reads Unspecified as
            // local, so switching to UtcNow would misinterpret existing captures.
#pragma warning disable RS0030
            FilePath = Path.Combine(CaptureDataDirectory, GetCaptureFileName(DateTime.Now) + YamlExtension);
#pragma warning restore RS0030
        }

        internal YamlSerializerOptions GetOrCreateSerializerOptions()
            => _serializerOptions ??= SerializerOptionsFactory.Create(ReplayableTypes);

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
