#nullable enable

﻿// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DeNA.Anjin;
using DeNA.Anjin.Agents;
using Ukai.UI;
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
        [Tooltip("Ukaiのキャプチャデータ（YAML形式）。本来はバックエンドから取得しますが、現時点ではAssets下にファイルを置いてください。")]
        public TextAsset capturedYaml;
        // TODO: 暫定。バックエンドから取得できるようにする（プレイヤー実行にも対応できる）

        /// <summary>
        /// Timeout in seconds for waiting UI elements to appear.
        /// It is **not the lifespan** of the <c>Agent</c> itself.
        /// </summary>
        [Tooltip("GameObjectの出現を待つタイムアウト時間（秒）。Agentの寿命ではないので注意。")]
        public double timeoutSeconds = 10D;

        /// <summary>
        /// Whether screenshot is enabled
        /// </summary>
        // public bool screenshotEnabled;

        /// <inheritdoc />
        public override async UniTask Run(CancellationToken cancellationToken)
        {
            string path = null;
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

                var replayController = ReplayController.Instance;
                replayController.Logger = Logger;
                // TODO: screenshotOptions

                await replayController.StartReplayAsync(path, ProgressAnchor.UpperLeft, DelayMode.NoDelay,
                    timeoutSeconds, cancellationToken);
            }
            catch (TimeoutException e)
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
