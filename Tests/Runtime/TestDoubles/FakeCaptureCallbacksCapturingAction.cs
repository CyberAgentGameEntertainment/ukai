// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// Captures an action from inside the start/stop callbacks, like a game title that records its own
    /// state when a capture begins or ends.
    /// </summary>
    public class FakeCaptureCallbacksCapturingAction : ICaptureStartCallbacks, ICaptureStopCallbacks
    {
        public int CallbackOrder => 0;

        public async UniTask AfterStartAsync(int channel, CancellationToken cancellationToken)
        {
            await CaptureController.Instance.CaptureActionAsync(new NoteAction("after start"), false,
                cancellationToken);
        }

        public async UniTask BeforeStopAsync(int channel, CancellationToken cancellationToken)
        {
            await CaptureController.Instance.CaptureActionAsync(new NoteAction("before stop"), false,
                cancellationToken);
        }
    }
}
