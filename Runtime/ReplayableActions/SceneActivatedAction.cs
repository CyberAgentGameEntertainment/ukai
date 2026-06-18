// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Log <see cref="SceneManager.activeSceneChanged"/> event.
    /// No operation during replays.
    /// </summary>
    /// <remarks>
    /// This action is not explicitly captured in the game title code.
    /// </remarks>
    [YamlObject(NamingConvention.LowerCamelCase)]
    internal partial struct SceneActivatedAction : IReplayableAction
    {
        /// <summary>
        /// Activated scene name.
        /// </summary>
        public string SceneName { get; set; }

        /// <summary>
        /// Activated scene file path.
        /// </summary>
        public string ScenePath { get; set; }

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
        [YamlIgnore] // Not serialized.
        public bool IgnoreClipping => false;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public uint ReplaySequence { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public string? IconText => null;

        [YamlConstructor]
        internal SceneActivatedAction(string sceneName, string scenePath, int frameCount, float unscaledTime,
            string? screenshot)
        {
            SceneName = sceneName;
            ScenePath = scenePath;
            FrameCount = frameCount;
            UnscaledTime = unscaledTime;
            Screenshot = screenshot;
            ReplaySequence = 0;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="scene"></param>
        public SceneActivatedAction(Scene scene)
        {
            SceneName = scene.name;
            ScenePath = scene.path;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
        }

        /// <inheritdoc/>
        /// <remarks>
        /// No operation because this action is ignored during replays.
        /// </remarks>
        public UniTask ReplayActionAsync(ReplayController _, CancellationToken __)
        {
            return UniTask.CompletedTask;
        }
    }
}
