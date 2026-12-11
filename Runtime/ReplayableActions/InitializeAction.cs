// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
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
    public partial class InitializeAction : ReplayableAction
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
        /// Not used; the replay uses <see cref="Config.TimeoutSeconds"/>.
        /// </summary>
        // [YamlIgnore] keeps the key out of new capture data, and VYaml skips the key in existing capture data.
        [Obsolete("Not used. The replay uses Config.TimeoutSeconds.")]
        [YamlIgnore]
        public double TimeoutSeconds { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override DelayType DelayType => DelayType.NoDelay;

        /// <inheritdoc/>
        /// <remarks>Not truncated when clipping</remarks>
        [YamlIgnore] // Not serialized.
        public override bool IgnoreClipping => true;

        /// <summary>
        /// Constructor that leaves every property at its default value.
        /// Used when no capture condition is recorded.
        /// </summary>
        // Leave the strings null rather than string.Empty, the same values VYaml assigns for missing keys.
#pragma warning disable CS8618
        [YamlConstructor]
        public InitializeAction()
        {
        }
#pragma warning restore CS8618

        /// <summary>
        /// Creates the capture conditions from the current environment.
        /// </summary>
        // A factory method rather than a constructor: the parameterless constructor is taken by the
        // [YamlConstructor] one, which must leave every property at its default.
        internal static InitializeAction FromCurrentEnvironment()
        {
            var action = new InitializeAction();
            action.SetupFromCurrentEnvironment();
            return action;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="timeoutSeconds">Not used</param>
        [Obsolete("The timeoutSeconds is not used. The replay uses Config.TimeoutSeconds.")]
#pragma warning disable CS8618 // Set in SetupFromCurrentEnvironment
        public InitializeAction(double timeoutSeconds)
        {
            SetupFromCurrentEnvironment();
            TimeoutSeconds = timeoutSeconds;
        }
#pragma warning restore CS8618

        private void SetupFromCurrentEnvironment()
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
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        // async without await: Awaitable has no completed instance to return, and an
        // AwaitableCompletionSource would allocate per call.
#pragma warning disable CS1998
        /// <inheritdoc/>
        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            if (SchemaVersion != CurrentSchemaVersion)
            {
                controller.Logger.Log(LogType.Warning,
                    $"Schema version mismatch: expected {CurrentSchemaVersion.ToString()}, but got {SchemaVersion.ToString()}. This may cause unexpected behavior.");
            }

            controller.InitialCondition = this;
        }
#pragma warning restore CS1998
    }
}
