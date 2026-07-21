// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;

namespace Ukai
{
    /// <summary>
    /// Callbacks called at the stop of capture.
    /// Register an implementation of this interface with <see cref="CaptureController.RegisterStopCallbacks"/> method.
    /// </summary>
    public interface ICaptureStopCallbacks
    {
        /// <summary>
        /// Callbacks with lower values are called before those with higher values.
        /// </summary>
        int CallbackOrder { get; }

        /// <summary>
        /// Callbacks immediately before capture stopped.
        /// The capture file is still open, allowing you to add information specific to your game title.
        /// </summary>
        /// <remarks>
        /// If you capture any actions in this method, use the <see cref="CaptureController.CaptureActionAsync(IReplayableAction,int,bool,CancellationToken)"/> method.
        /// </remarks>
        /// <param name="channel">Target channel id</param>
        /// <param name="cancellationToken">Cancellation token</param>
        UniTask BeforeStopAsync(int channel, CancellationToken cancellationToken);
    }
}
