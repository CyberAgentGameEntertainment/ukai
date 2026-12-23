// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using DeNA.Anjin;
using DeNA.Anjin.Agents;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Ukai.AnjinExtensions.Agents
{
    /// <summary>
    /// Playback Agent for Ukai package.
    /// </summary>
    [CreateAssetMenu(fileName = "New UkaiPlaybackAgent", menuName = "Anjin/Ukai Playback Agent", order = 35)]
    public class UkaiPlaybackAgent : AbstractAgent
    {
        /// <summary>
        /// YAML file captured by Ukai package
        /// </summary>
        [Tooltip("YAML file captured by Ukai package")]
        public TextAsset capturedYaml;

        /// <summary>
        /// Timeout in seconds for waiting for each UI element to appear.
        /// It is **not the lifespan** of the <c>Agent</c> itself.
        /// </summary>
        [Tooltip("Timeout in seconds for waiting for each UI element to appear. It is **not the lifespan** of the <c>Agent</c> itself.")]
        public float timeoutSeconds = 10.0f;

        /// <inheritdoc />
        public override async UniTask Run(CancellationToken cancellationToken)
        {
            string? path = null;
#if UNITY_EDITOR
            path = AssetDatabase.GetAssetPath(capturedYaml);
#endif
            if (path == null)
            {
                var message = $"Captured YAML file is not assigned or invalid.";
                Logger.Log(message);
                AutopilotInstance.TerminateAsync(ExitCode.AutopilotFailed, message).Forget();
                return;
            }

            try
            {
                Logger.Log($"Enter {this.name}.Run()");

                var config = new Config
                {
                    FilePath = Path.GetFullPath(path),
                    TimeoutSeconds = timeoutSeconds,
                    LogException = true,
                    Logger = Logger,
                    ShowActionSequenceWindow = false,
                };
                await ReplayController.Instance.StartReplayAsync(config, cancellationToken);
            }
            catch (Exception e)
            {
                var message = $"{e.GetType().Name}: {e.Message}";
                Logger.Log(message);
                AutopilotInstance.TerminateAsync(ExitCode.AutopilotFailed, message, e.StackTrace).Forget();
            }
            finally
            {
                Logger.Log($"Exit {this.name}.Run()");
            }
        }
    }
}
