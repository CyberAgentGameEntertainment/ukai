// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Initialize action that captures the initial condition of the game for replay purposes.
    /// </summary>
    /// <remarks>
    /// This action is not explicitly captured in the game title code.
    /// </remarks>
    [YamlObject]
    public partial class InitializeAction : IReplayableAction, IEquatable<InitializeAction>
    {
        private const int CurrentSchemaVersion = 6;

        /// <summary>
        /// YAML schema version.
        /// </summary>
        public int SchemaVersion { get; set; }

        /// <summary>
        /// Capture start date and time.
        /// Used in conjunction with <see cref="DeviceUniqueIdentifier"/> as the capture data identifier on the cloud.
        /// </summary>
        public DateTime CaptureDateTime { get; set; }

        /// <summary>
        /// Device unique identifier from <see cref="UnityEngine.SystemInfo"/>.
        /// Used in conjunction with <see cref="CaptureDateTime"/> as the capture data identifier on the cloud.
        /// </summary>
        /// <see href="https://docs.unity3d.com/ScriptReference/SystemInfo-deviceUniqueIdentifier.html"/>
        public string DeviceUniqueIdentifier { get; set; }

        /// <summary>
        /// Device name from <see cref="UnityEngine.SystemInfo"/>.
        /// Use as default display name.
        /// </summary>
        /// <see href="https://docs.unity3d.com/ScriptReference/SystemInfo-deviceModel.html"/>
        public string DeviceName { get; set; }

        /// <summary>
        /// Device model name from <see cref="UnityEngine.SystemInfo"/>.
        /// </summary>
        /// <see href="https://docs.unity3d.com/ScriptReference/SystemInfo-deviceModel.html"/>
        public string DeviceModel { get; set; }

        /// <summary>
        /// Operating system name with version from <see cref="UnityEngine.SystemInfo"/>.
        /// </summary>
        /// <see href="https://docs.unity3d.com/ScriptReference/SystemInfo-operatingSystem.html"/>
        public string OperatingSystem { get; set; }

        /// <summary>
        /// Captured screen width in pixels.
        /// </summary>
        public int ScreenWidth { get; set; }

        /// <summary>
        /// Captured screen height in pixels.
        /// </summary>
        public int ScreenHeight { get; set; }

        /// <summary>
        /// <see cref="Application.version"/>.
        /// </summary>
        public string ApplicationVersion { get; set; }

        /// <summary>
        /// <see cref="Application.unityVersion"/>.
        /// </summary>
        public string UnityVersion { get; set; }

        /// <summary>
        /// Active scene name at the time of starting capture.
        /// </summary>
        public string ActiveSceneName { get; set; }

        /// <summary>
        /// Default timeout in seconds.
        /// The timeout time is specified when the replay starts, but this is used when you want to set a large value in advance in the YAML file.
        /// </summary>
        public double TimeoutSeconds { get; set; }

        /// <inheritdoc/>
        public int FrameCount { get; set; }

        /// <inheritdoc/>
        public float UnscaledTime { get; set; }

        /// <inheritdoc/>
        public string? Screenshot { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public DelayType DelayType => DelayType.NoDelay;

        /// <inheritdoc/>
        /// <remarks>Not truncated when clipping</remarks>
        [YamlIgnore] // Not serialized.
        public bool IgnoreClipping => true;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public uint ReplaySequence { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public string? IconText => null;

        /// <summary>
        /// Constructor that leaves every property at its default value.
        /// Used when no capture condition is recorded.
        /// </summary>
        // Leave the strings null rather than string.Empty, the same values VYaml assigns for missing keys.
#pragma warning disable CS8618
        public InitializeAction()
        {
        }
#pragma warning restore CS8618

        /// <summary>
        /// Constructor to used in tests.
        /// </summary>
        [YamlConstructor]
        internal InitializeAction(int schemaVersion, DateTime captureDateTime, string deviceUniqueIdentifier,
            string deviceName, string deviceModel, string operatingSystem,
            int screenWidth, int screenHeight, string applicationVersion, string unityVersion, string activeSceneName,
            double timeoutSeconds, int frameCount, float unscaledTime, string? screenshot)
        {
            SchemaVersion = schemaVersion;
            CaptureDateTime = captureDateTime;
            DeviceUniqueIdentifier = deviceUniqueIdentifier;
            DeviceName = deviceName;
            DeviceModel = deviceModel;
            OperatingSystem = operatingSystem;
            ScreenWidth = screenWidth;
            ScreenHeight = screenHeight;
            ApplicationVersion = applicationVersion;
            UnityVersion = unityVersion;
            ActiveSceneName = activeSceneName;
            TimeoutSeconds = timeoutSeconds;
            FrameCount = frameCount;
            UnscaledTime = unscaledTime;
            Screenshot = screenshot;
            ReplaySequence = 0;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        public InitializeAction(double timeoutSeconds)
        {
            SchemaVersion = CurrentSchemaVersion;
            // DateTime.Now (banned as RS0030) is intentional here: CaptureDateTime round-trips through
            // YAML with DateTimeKind lost (Unspecified), and BigQueryTimestamp deliberately reads
            // Unspecified as local -- switching to UtcNow would break the identifier round-trip for
            // existing captures.
#pragma warning disable RS0030
            CaptureDateTime = DateTime.Now;
#pragma warning restore RS0030
            DeviceUniqueIdentifier = SystemInfo.deviceUniqueIdentifier;
            DeviceName = SystemInfo.deviceName;
            DeviceModel = SystemInfo.deviceModel;
            OperatingSystem = SystemInfo.operatingSystem;
            ScreenWidth = Screen.width;
            ScreenHeight = Screen.height;
            ApplicationVersion = Application.version;
            UnityVersion = Application.unityVersion;
            ActiveSceneName = SceneManager.GetActiveScene().name;
            TimeoutSeconds = timeoutSeconds;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
        }

        /// <inheritdoc/>
        public UniTask ReplayActionAsync(ReplayController controller, CancellationToken cancellationToken = default)
        {
            if (SchemaVersion != CurrentSchemaVersion)
            {
                controller.Logger.Log(LogType.Warning,
                    $"Schema version mismatch: expected {CurrentSchemaVersion.ToString()}, but got {SchemaVersion.ToString()}. This may cause unexpected behavior.");
            }

            controller.InitialCondition = this;
            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        public bool Equals(InitializeAction? other) =>
            other is not null &&
            SchemaVersion == other.SchemaVersion &&
            CaptureDateTime.Equals(other.CaptureDateTime) &&
            DeviceUniqueIdentifier == other.DeviceUniqueIdentifier &&
            DeviceName == other.DeviceName &&
            DeviceModel == other.DeviceModel &&
            OperatingSystem == other.OperatingSystem &&
            ScreenWidth == other.ScreenWidth &&
            ScreenHeight == other.ScreenHeight &&
            ApplicationVersion == other.ApplicationVersion &&
            UnityVersion == other.UnityVersion &&
            ActiveSceneName == other.ActiveSceneName &&
            TimeoutSeconds.Equals(other.TimeoutSeconds) &&
            FrameCount == other.FrameCount &&
            UnscaledTime.Equals(other.UnscaledTime) &&
            Screenshot == other.Screenshot &&
            ReplaySequence == other.ReplaySequence;

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is InitializeAction other && Equals(other);

        /// <inheritdoc/>
        // Mutable members are hashed on purpose: nothing mutates the action after it is read for replay,
        // so its hash stays stable while it is a dictionary key.
        [SuppressMessage("ReSharper", "NonReadonlyMemberInGetHashCode")]
        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(SchemaVersion);
            hash.Add(CaptureDateTime);
            hash.Add(DeviceUniqueIdentifier);
            hash.Add(DeviceName);
            hash.Add(DeviceModel);
            hash.Add(OperatingSystem);
            hash.Add(ScreenWidth);
            hash.Add(ScreenHeight);
            hash.Add(ApplicationVersion);
            hash.Add(UnityVersion);
            hash.Add(ActiveSceneName);
            hash.Add(TimeoutSeconds);
            hash.Add(FrameCount);
            hash.Add(UnscaledTime);
            hash.Add(Screenshot);
            hash.Add(ReplaySequence);
            return hash.ToHashCode();
        }

        public static bool operator ==(InitializeAction? left, InitializeAction? right) => Equals(left, right);

        public static bool operator !=(InitializeAction? left, InitializeAction? right) => !Equals(left, right);
    }
}
