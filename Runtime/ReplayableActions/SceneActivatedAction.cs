// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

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
    [YamlObject]
    internal partial class SceneActivatedAction : ReplayableAction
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
        [YamlIgnore] // Not serialized.
        public override DelayType DelayType => DelayType.NoDelay;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override bool IgnoreClipping => false;

        [YamlConstructor]
        internal SceneActivatedAction(string sceneName, string scenePath, int frameCount, float unscaledTime,
            string? screenshot)
        {
            SceneName = sceneName;
            ScenePath = scenePath;
            FrameCount = frameCount;
            UnscaledTime = unscaledTime;
            Screenshot = screenshot;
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
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        /// <inheritdoc/>
        /// <remarks>
        /// No operation because this action is ignored during replays.
        /// </remarks>
        public override UniTask ReplayActionAsync(ReplayController _, CancellationToken __ = default)
        {
            return UniTask.CompletedTask;
        }
    }
}
