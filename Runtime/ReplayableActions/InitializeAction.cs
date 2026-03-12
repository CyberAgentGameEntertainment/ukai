// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Initialize action that captures the initial condition of the game for replay purposes.
    /// </summary>
    /// <remarks>
    /// This action is not explicitly captured in the game title code.
    /// </remarks>
    [YamlSerializable]
    public partial struct InitializeAction : IReplayableAction
    {
        private const int CurrentSchemaVersion = 5;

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
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string DeviceUniqueIdentifier { get; set; }

        /// <summary>
        /// Device name from <see cref="UnityEngine.SystemInfo"/>.
        /// Use as default display name.
        /// </summary>
        /// <see href="https://docs.unity3d.com/ScriptReference/SystemInfo-deviceModel.html"/>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string DeviceName { get; set; }

        /// <summary>
        /// Device model name from <see cref="UnityEngine.SystemInfo"/>.
        /// </summary>
        /// <see href="https://docs.unity3d.com/ScriptReference/SystemInfo-deviceModel.html"/>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string DeviceModel { get; set; }

        /// <summary>
        /// Operating system name with version from <see cref="UnityEngine.SystemInfo"/>.
        /// </summary>
        /// <see href="https://docs.unity3d.com/ScriptReference/SystemInfo-operatingSystem.html"/>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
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
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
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
        public string Screenshot { get; set; }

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
        public string IconText => null;

        /// <summary>
        /// Constructor to used in tests.
        /// </summary>
        internal InitializeAction(int schemaVersion, DateTime captureDateTime, string deviceUniqueIdentifier,
            string deviceName, string deviceModel, string operatingSystem,
            int screenWidth, int screenHeight, string applicationVersion, string unityVersion, string activeSceneName,
            double timeoutSeconds, int frameCount, float unscaledTime, string screenshot)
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
            CaptureDateTime = DateTime.Now;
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
        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            if (SchemaVersion != CurrentSchemaVersion)
            {
                controller.Logger.Log(LogType.Warning,
                    $"Schema version mismatch: expected {CurrentSchemaVersion}, but got {SchemaVersion}. This may cause unexpected behavior.");
            }

            controller.InitialCondition = this;
            await UniTask.CompletedTask;
        }
    }
}
