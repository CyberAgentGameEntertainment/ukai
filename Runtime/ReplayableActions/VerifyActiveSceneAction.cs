// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Verify the active scene name for replay purposes.
    /// </summary>
    /// <remarks>
    /// This action is not explicitly captured in the game title code.
    /// </remarks>
    [YamlObject]
    public partial class VerifyActiveSceneAction : ReplayableAction, ICaptureStartCallbacks
    {
        /// <summary>
        /// Active scene name.
        /// </summary>
        public string ActiveSceneName { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override DelayType DelayType => DelayType.NoDelay;

        /// <inheritdoc/>
        /// <remarks>Not truncated when clipping</remarks>
        [YamlIgnore] // Not serialized.
        public override bool IgnoreClipping => true;

        /// <summary>
        /// Default constructor to use when capturing an action.
        /// </summary>
        public VerifyActiveSceneAction()
        {
            ActiveSceneName = SceneManager.GetActiveScene().name;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;
        }

        // async without await: Awaitable has no completed instance to return, and an
        // AwaitableCompletionSource would allocate per call.
#pragma warning disable CS1998
        /// <inheritdoc/>
        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            var currentActiveSceneName = SceneManager.GetActiveScene().name;
            if (ActiveSceneName != currentActiveSceneName)
            {
                throw new InvalidDataException(
                    $"Active scene mismatch: expected {ActiveSceneName}, but was {currentActiveSceneName}.");
            }
        }
#pragma warning restore CS1998

        /// <inheritdoc/>
        [YamlIgnore]                       // Not serialized.
        public int CallbackOrder => 10000; // Ensure this runs after other start callbacks.

        /// <inheritdoc/>
        public async Awaitable AfterStartAsync(int channel, CancellationToken cancellationToken = default)
        {
            var action = new VerifyActiveSceneAction();
            await CaptureController.Instance.CaptureActionAsync(action, channel, false, cancellationToken);
        }
    }
}
