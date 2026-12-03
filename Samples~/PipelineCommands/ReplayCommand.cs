// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Unity.Pipeline.Commands;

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
            await Task.CompletedTask;
            return default;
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
            await UniTask.CompletedTask;
            return null!;
        }
    }
}
