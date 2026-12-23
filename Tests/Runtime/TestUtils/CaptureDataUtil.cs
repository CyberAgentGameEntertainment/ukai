// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ukai.ReplayableActions;
using TestHelper.RuntimeInternals;

namespace Ukai.TestUtils
{
    internal static class CaptureDataUtil
    {
        /// <summary>
        /// Writes the actions as capture data and returns a config that fast replays it without delays.
        /// </summary>
        internal static Config CreateReplayConfig(IEnumerable<ReplayableAction> actions, int fastReplayTimeScale,
            int fastReplayActionCount) => new()
        {
            FilePath = Write(actions),
            DelayMode = DelayMode.NoDelay,
            ShowActionSequenceWindow = false,
            LogException = true,
            FastReplay = true,
            FastReplayTimeScale = fastReplayTimeScale,
            FastReplayActionCount = fastReplayActionCount,
        };

        /// <summary>
        /// Writes the actions as capture data and returns its path.
        /// </summary>
        private static string Write(IEnumerable<ReplayableAction> actions)
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new Config();
            File.WriteAllText(path,
                string.Concat(actions.Select(action => $"---\n{config.SerializeToString(action)}")));
            return path;
        }
    }
}
