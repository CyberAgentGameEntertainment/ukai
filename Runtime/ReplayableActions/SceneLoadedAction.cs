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
    /// Log <see cref="SceneManager.sceneLoaded"/> event.
    /// No operation during replays.
    /// </summary>
    /// <remarks>
    /// This action is not explicitly captured in the game title code.
    /// </remarks>
    [YamlObject]
    internal partial class SceneLoadedAction : ReplayableAction
    {
        /// <summary>
        /// Loaded scene name.
        /// </summary>
        public string SceneName { get; set; }

        /// <summary>
        /// Loaded scene file path.
        /// </summary>
        public string ScenePath { get; set; }

        /// <summary>
        /// Load scene mode (single/additive).
        /// </summary>
        /// <remarks>
        /// When it is <c>Single</c>, a separate <c>activeSceneChanged</c> event is also fired,
        /// so if you only want to see the scene activate, you don't need to see this action.
        /// </remarks>
        public string LoadSceneMode { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override DelayType DelayType => DelayType.NoDelay;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override bool IgnoreClipping => false;

        /// <summary>
        /// Constructor that leaves every property at its default value.
        /// </summary>
#pragma warning disable CS8618
        [YamlConstructor]
        public SceneLoadedAction()
        {
        }
#pragma warning restore CS8618

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="scene">Loaded scene</param>
        /// <param name="mode">Load scene mode (single/additive)</param>
        public SceneLoadedAction(Scene scene, LoadSceneMode mode)
        {
            SceneName = scene.name;
            ScenePath = scene.path;
            LoadSceneMode = mode.ToString();
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        // async without await: Awaitable has no completed instance to return, and an
        // AwaitableCompletionSource would allocate per call.
#pragma warning disable CS1998
        /// <inheritdoc/>
        /// <remarks>
        /// No operation because this action is ignored during replays.
        /// </remarks>
        public override async Awaitable ReplayActionAsync(ReplayController _, CancellationToken __ = default)
        {
        }
#pragma warning restore CS1998
    }
}
