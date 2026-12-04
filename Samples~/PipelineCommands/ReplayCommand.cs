// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Unity.Pipeline.Commands;
using UnityEngine;

// Unity imports a sample under Assets/Samples/<package>/<version>/, so a namespace that follows the file location
// would change with every package version.
// ReSharper disable once CheckNamespace
namespace Ukai.PipelineCommands
{
    /// <summary>
    /// <c>ukai replay</c> command for the <c>unity</c> CLI of com.unity.pipeline package.
    /// </summary>
    public static class ReplayCommand
    {
        /// <summary>
        /// Replays the capture data YAML piped to standard input.
        /// </summary>
        // timeoutInSeconds is declared only to raise the pipeline's request timeout from its default 60 s,
        // which is too short for a replay; the pipeline cancels cmd.CancellationToken when it runs out.
        [CliGroupCommand("ukai",
            "Replay the Ukai capture data YAML piped to standard input. Requires Play Mode.",
            Effect = CommandEffect.Additive, Tags = new[] { "runtime" })]
        public static async Task<ExitCode> Replay(
            CommandContext cmd,
            [CliArg("delay-mode", "How to wait between actions: NoDelay, DelayByFrameCount, or DelayByTimestamp")]
            DelayMode delayMode = DelayMode.NoDelay,
            [CliArg("find-timeout", "Timeout in seconds for finding each target GameObject")]
            float findTimeout = 10.0f,
            [CliArg("timeout", "Timeout in seconds for the whole command")]
            double timeoutInSeconds = 600)
        {
            if (!Application.isPlaying)
            {
                cmd.Log.Error("Not in Play Mode. Enter Play Mode before replaying.");
                return ExitCode.Failed;
            }

            var yaml = await ReadStandardInputAsync(cmd);
            cmd.CancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(yaml))
            {
                cmd.Log.Error("No capture data YAML on standard input.");
                return ExitCode.InvalidUsage;
            }

            try
            {
                var path = await ReplayAsync(yaml, delayMode, findTimeout, cmd.CancellationToken);
                cmd.Log.Info($"Replayed {path}");
                return ExitCode.Success;
            }
            catch (OperationCanceledException)
            {
                throw; // the pipeline reports cancellation itself
            }
            catch (Exception e)
            {
                cmd.Log.Error($"{e.GetType().Name}: {e.Message}");
                return ExitCode.Failed;
            }
        }

        private static async Task<string> ReadStandardInputAsync(CommandContext cmd)
        {
            using var stream = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = await cmd.Std.In.ReadAsync(buffer)) > 0)
            {
                stream.Write(buffer, 0, read);
            }

            return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
        }

        /// <summary>
        /// Writes the capture data YAML to a new file under <c>Application.temporaryCachePath</c> and replays it.
        /// </summary>
        /// <param name="yaml">Capture data YAML</param>
        /// <param name="delayMode">How to wait between actions</param>
        /// <param name="findTimeoutSeconds">Timeout in seconds for finding each target GameObject</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Path of the written YAML file; it is kept after replay</returns>
        public static async UniTask<string> ReplayAsync(string yaml, DelayMode delayMode, float findTimeoutSeconds,
            CancellationToken cancellationToken = default)
        {
            var directory = Path.Combine(Application.temporaryCachePath, "Ukai");
            Directory.CreateDirectory(directory);
            // Config.GetCaptureFileName is internal, and a timestamp can collide within a second.
            var path = Path.Combine(directory, $"{Guid.NewGuid():N}.yaml");
            await File.WriteAllTextAsync(path, yaml, cancellationToken);

            var config = new Config
            {
                FilePath = path,
                DelayMode = delayMode,
                TimeoutSeconds = findTimeoutSeconds,
                LogException = true,
                ShowActionSequenceWindow = false, // a failed action throws instead of pausing for user input
            };
            await ReplayController.Instance.StartReplayAsync(config, cancellationToken);
            return path;
        }
    }
}
