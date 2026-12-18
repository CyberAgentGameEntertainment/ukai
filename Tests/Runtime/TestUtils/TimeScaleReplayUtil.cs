// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using TestHelper.RuntimeInternals;
using UnityEngine;

namespace Ukai.TestUtils
{
    /// <summary>
    /// Capture data and observation shared by the tests of replays that must leave <see cref="Time.timeScale"/> alone.
    /// </summary>
    internal static class TimeScaleReplayUtil
    {
        /// <summary>
        /// Writes capture data of two <c>StubDelayedNoteAction</c>s, one second apart, and returns its path.
        /// </summary>
        /// <remarks>
        /// Not NoteAction: the Delayer does not wait before it.
        /// The first action is delayed too: without a wait before it, the replay passes the fast-replay period
        /// within StartReplayAsync's synchronous part, before the test can observe Time.timeScale.
        /// </remarks>
        internal static string CreateYamlWithTwoDelayedActionsOneSecondApart()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, @"---
!StubDelayedNoteAction
notes: first
frameCount: 1
unscaledTime: 1.0
screenshot: null
---
!StubDelayedNoteAction
notes: second
frameCount: 2
unscaledTime: 2.0
screenshot: null
");
            return path;
        }

        /// <summary>
        /// Replays <paramref name="config"/> and returns <see cref="Time.timeScale"/> sampled when the replay starts,
        /// every frame until it completes, and after it.
        /// </summary>
        internal static async Task<List<float>> ReplayAndObserveTimeScaleAsync(Config config)
        {
            var task = ReplayController.Instance.StartReplayAsync(config);
            var observed = new List<float> { Time.timeScale };
            while (!task.IsCompleted)
            {
                await UniTask.Yield();
                observed.Add(Time.timeScale);
            }

            await task;
            observed.Add(Time.timeScale);
            return observed;
        }
    }
}
