// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;

namespace Ukai
{
    /// <summary>
    /// Callbacks called at the start and stop of capture.
    /// Register an implementation of this interface with the <see cref="CaptureController.RegisterStartCallbacks"/>
    /// and <see cref="CaptureController.RegisterStopCallbacks"/> methods.
    /// </summary>
    [Obsolete("Use ICaptureStartCallbacks and ICaptureStopCallbacks instead.", true)]
    public interface ICaptureCallbacks
    {
        /// <summary>
        /// Callbacks immediately after capture started.
        /// The capture file is open, ready to write information specific to your game title.
        /// </summary>
        /// <remarks>
        /// If you capture any actions in this method, use the <see cref="CaptureController.CaptureActionAsync(IReplayableAction,int,bool,CancellationToken)"/> method with <see cref="channel"/>.
        /// </remarks>
        UniTask AfterStartedAsync(int channel);

        /// <summary>
        /// Callbacks immediately before capture stopped.
        /// The capture file is still open, allowing you to add information specific to your game title.
        /// </summary>
        /// <remarks>
        /// If you capture any actions in this method, use the <see cref="CaptureController.CaptureActionAsync(IReplayableAction,int,bool,CancellationToken)"/> method with <see cref="channel"/>.
        /// </remarks>
        UniTask BeforeStoppedAsync(int channel);
    }
}
