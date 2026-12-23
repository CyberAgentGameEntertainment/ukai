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
