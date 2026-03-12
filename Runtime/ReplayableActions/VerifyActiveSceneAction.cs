// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Verify the active scene name for replay purposes.
    /// </summary>
    /// <remarks>
    /// This action is not explicitly captured in the game title code.
    /// </remarks>
    [YamlSerializable]
    public partial class VerifyActiveSceneAction : IReplayableAction, ICaptureStartCallbacks
    {
        /// <summary>
        /// Active scene name.
        /// </summary>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string ActiveSceneName { get; set; }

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
        /// Default constructor to use when capturing an action.
        /// </summary>
        public VerifyActiveSceneAction()
        {
            ActiveSceneName = SceneManager.GetActiveScene().name;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;
        }

        /// <inheritdoc/>
        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            var currentActiveSceneName = SceneManager.GetActiveScene().name;
            if (ActiveSceneName != currentActiveSceneName)
            {
                throw new InvalidDataException(
                    $"Active scene mismatch: expected {ActiveSceneName}, but was {currentActiveSceneName}.");
            }

            await UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        [YamlIgnore]                       // Not serialized.
        public int CallbackOrder => 10000; // Ensure this runs after other start callbacks.

        /// <inheritdoc/>
        public async UniTask AfterStartAsync(int channel, CancellationToken cancellationToken)
        {
            var action = new VerifyActiveSceneAction();
            await CaptureController.Instance.CaptureActionAsync(action, channel, false, cancellationToken);
        }
    }
}
