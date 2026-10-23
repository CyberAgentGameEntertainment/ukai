// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Internals;
using Ukai.ReplayableActions;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ukai
{
    /// <summary>
    /// Capturing user operations.
    /// </summary>
    public sealed class CaptureController : IDisposable
    {
        private static CaptureController? s_instance;

        /// <summary>
        /// Singleton instance.
        /// </summary>
        public static CaptureController Instance => s_instance ??= new CaptureController();

        /// <summary>
        /// Disposing the singleton instance, after any capture write in flight completes.
        /// </summary>
        /// <param name="cancellationToken">A token to observe while waiting for the write in flight.</param>
        internal static async UniTask DisposeInstanceAsync(CancellationToken cancellationToken = default)
        {
            if (s_instance != null)
            {
                await s_instance.DisposeAsync(cancellationToken);
            }

            // IDISP003 does not recognize the UniTask-returning DisposeAsync above as disposal;
            // it only knows Dispose() and IAsyncDisposable.DisposeAsync(), which returns ValueTask.
#pragma warning disable IDISP003
            s_instance = null;
#pragma warning restore IDISP003
        }

        /// <summary>
        /// Disposing the singleton instance without waiting for a capture write in flight.
        /// </summary>
        /// <remarks>
        /// Carries the limitation described on <see cref="Dispose"/>: an instance with a capture write in
        /// flight keeps its channels open.
        /// </remarks>
        [Obsolete("Use DisposeInstanceAsync instead. This cannot wait for a capture write in flight, " +
                  "so it leaves the channels open when one is.")]
        internal static void DisposeInstance()
        {
            s_instance?.Dispose();
            s_instance = null;
        }

        /// <summary>
        /// True if at least one channel is capturing.
        /// </summary>
        public bool IsCapturing => _channels.Count > 0;

        /// <summary>
        /// True if specify channel is capturing.
        /// </summary>
        public bool IsCapturingChannel(int channel) => _channels.ContainsKey(channel);

        /// <summary>
        /// Paginators used by capture-time action constructors:
        /// <see cref="Config.PaginatorPool"/> of the capturing channel with the lowest channel number,
        /// or the default registrations when not capturing.
        /// </summary>
        /// <remarks>
        /// Channels are assumed to share paginator registrations.
        /// </remarks>
        internal PaginatorPool PaginatorPool
        {
            get
            {
                // Min key instead of the first entry: Dictionary enumeration order is not guaranteed.
                CaptureChannel? lowest = null;
                var lowestKey = int.MaxValue;
                foreach (var (key, channel) in _channels)
                {
                    if (key <= lowestKey)
                    {
                        lowest = channel;
                        lowestKey = key;
                    }
                }

                return lowest?.Config.PaginatorPool ?? (_defaultPaginatorPool ??= Config.CreateDefaultPaginatorPool());
            }
        }

        private PaginatorPool? _defaultPaginatorPool;

        /// <summary>
        /// Guards <see cref="_channels"/>. Held across every enumeration of it and across every open and
        /// close, so that a channel can neither appear nor disappear while an action is being written.
        /// </summary>
        private readonly SemaphoreSlim _channelsSemaphore = new SemaphoreSlim(1, 1);

        private readonly Dictionary<int, CaptureChannel> _channels = new Dictionary<int, CaptureChannel>();
        private readonly SceneEventCapturer _sceneEventCapturer = new SceneEventCapturer();

        private bool _disposed;

        private readonly List<ICaptureStartCallbacks> _captureStartCallbacks = new List<ICaptureStartCallbacks>();
        private readonly List<ICaptureStopCallbacks> _captureStopCallbacks = new List<ICaptureStopCallbacks>();

        /// <summary>
        /// Registers callbacks for start capture events.
        /// </summary>
        /// <param name="callbacks"></param>
        public void RegisterStartCallbacks(ICaptureStartCallbacks callbacks)
        {
            if (!_captureStartCallbacks.Contains(callbacks))
            {
                _captureStartCallbacks.Add(callbacks);
            }
        }

        /// <summary>
        /// Unregisters callbacks for start capture events.
        /// </summary>
        /// <param name="callbacks"></param>
        public void UnregisterStartCallbacks(ICaptureStartCallbacks callbacks)
        {
            _captureStartCallbacks.Remove(callbacks);
        }

        /// <summary>
        /// Clear callbacks.
        /// </summary>
        public void ClearStartCallbacks()
        {
            _captureStartCallbacks.Clear();
        }

        /// <summary>
        /// Registers callbacks for stop capture events.
        /// </summary>
        /// <param name="callbacks"></param>
        public void RegisterStopCallbacks(ICaptureStopCallbacks callbacks)
        {
            if (!_captureStopCallbacks.Contains(callbacks))
            {
                _captureStopCallbacks.Add(callbacks);
            }
        }

        /// <summary>
        /// Unregisters callbacks for stop capture events.
        /// </summary>
        /// <param name="callbacks"></param>
        public void UnregisterStopCallbacks(ICaptureStopCallbacks callbacks)
        {
            _captureStopCallbacks.Remove(callbacks);
        }

        /// <summary>
        /// Clear callbacks.
        /// </summary>
        public void ClearStopCallbacks()
        {
            _captureStopCallbacks.Clear();
        }

        /// <summary>
        /// Constructor.
        /// Set default callback to verify active scene at the start of capture.
        /// </summary>
        private CaptureController()
        {
            RegisterStartCallbacks(new VerifyActiveSceneAction());
        }

        /// <summary>
        /// Disposing channel resources, after any capture write in flight completes.
        /// </summary>
        /// <param name="cancellationToken">A token to observe while waiting for the write in flight.</param>
        public async UniTask DisposeAsync(CancellationToken cancellationToken = default)
        {
            if (_disposed)
            {
                return;
            }

            // Claim the disposal before the wait, not after it: a second call would otherwise pass the
            // guard above while this one waits, and then wait on a semaphore this one is about to dispose.
            _disposed = true;
            try
            {
                await _channelsSemaphore.WaitAsync(cancellationToken);
            }
            catch
            {
                _disposed = false;
                throw;
            }

            try
            {
                foreach (var channel in _channels.Values)
                {
                    channel.Dispose();
                }

                _channels.Clear();
            }
            finally
            {
                // Disposed while still held, rather than released first: the controller is finished, and
                // releasing would only let a queued write reach channels that are already disposed.
                _channelsSemaphore.Dispose();
                _sceneEventCapturer.Dispose();
            }
        }

        /// <summary>
        /// Disposing channel resources without waiting for a capture write in flight.
        /// </summary>
        /// <remarks>
        /// Incomplete by construction: a capture write in flight cannot be waited for here, because its
        /// continuation needs the thread a synchronous wait would hold, so this leaves the channels open
        /// and logs a warning instead. <see cref="DisposeAsync"/> is the variant that waits.
        /// </remarks>
        [Obsolete("Use DisposeAsync instead. This cannot wait for a capture write in flight, " +
                  "so it leaves the channels open when one is.")]
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            // Skip the teardown rather than tearing down anyway: a write resuming into a cleared channel
            // collection and a disposed semaphore throws, and leaving the channels to the garbage
            // collector is the lesser fault.
            if (!_channelsSemaphore.Wait(0))
            {
                Debug.LogWarning("CaptureController: Disposed while a capture write was in flight, " +
                                 "so its channels stay open. Use DisposeAsync to wait for the write.");
                return;
            }

            foreach (var channel in _channels.Values)
            {
                channel.Dispose();
            }

            _channels.Clear();
            _disposed = true;
            _channelsSemaphore.Dispose();
            _sceneEventCapturer.Dispose();
        }

        /// <summary>
        /// Fired after <see cref="StopCaptureAsync"/> completes (channel disposed, metadata finalized).
        /// </summary>
        internal event Action<int, Datastore.Metadata>? CaptureStopped;

        /// <summary>
        /// Starts capturing and initializes the output file for writing capture data.
        /// </summary>
        /// <param name="config">Capture configurations.</param>
        /// <param name="cancellationToken">A token to observe while waiting for the task to complete.</param>
        /// <returns>A task that represents the asynchronous start capture operation.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a capture is already in progress or if a replay is currently active.
        /// </exception>
        [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP003:Dispose previous before re-assigning")]
        public async UniTask StartCaptureAsync(Config config, CancellationToken cancellationToken = default)
        {
            var initAction = new InitializeAction(1D);
            await _channelsSemaphore.WaitAsync(cancellationToken);
            CaptureChannel? channel = null;
            try
            {
                // Check inside the lock rather than before taking it: the wait lasts as long as a write
                // in flight, which is long enough for a concurrent start to slip between the check and
                // the Add and leave an output file open that nothing owns.
                if (_channels.ContainsKey(config.Channel))
                {
                    throw new InvalidOperationException(
                        $"Capture is already in progress on channel {config.Channel.ToString()}.");
                }

                if (ReplayController.Instance.IsReplaying)
                {
                    throw new InvalidOperationException("Replay is in progress.");
                }

                channel = new CaptureChannel(config);
                channel.Initialize(() =>
                {
                    // ReSharper disable once MethodSupportsCancellation
                    Instance.StopCaptureAsync(config.Channel).Forget();
                });

                _channels.Add(config.Channel, channel);

                // Write the header while still holding the lock, instead of releasing right after Add:
                // a write loop queued on the semaphore would otherwise reach the new channel first and
                // put its action ahead of the InitializeAction.
                await CaptureActionAsync(initAction, channel, true, cancellationToken);
            }
            catch
            {
                // Unregister and dispose rather than letting the channel escape: its output file is
                // opened with FileShare.None, so an orphan keeps the path locked for the whole session.
                if (channel != null)
                {
                    _channels.Remove(config.Channel);
                    channel.Dispose();
                }

                throw;
            }
            finally
            {
                _channelsSemaphore.Release();
            }

            channel.Metadata.CaptureConditions = initAction;

            // Insertion sort instead of List.Sort: the OrderBy this replaces was stable, so callbacks
            // with equal CallbackOrder must keep their registration order.
            var startCallbacks = new List<ICaptureStartCallbacks>(_captureStartCallbacks);
            for (var i = 1; i < startCallbacks.Count; i++)
            {
                var current = startCallbacks[i];
                var j = i - 1;
                while (j >= 0 && startCallbacks[j].CallbackOrder > current.CallbackOrder)
                {
                    startCallbacks[j + 1] = startCallbacks[j];
                    j--;
                }

                startCallbacks[j + 1] = current;
            }

            foreach (var callbacks in startCallbacks)
            {
                await callbacks.AfterStartAsync(config.Channel, cancellationToken);
            }
        }

        /// <summary>
        /// Stops capturing on the specified channel.
        /// A stop issued for a channel another stop is already closing logs a warning and returns.
        /// </summary>
        /// <param name="channel">Channel number to stop</param>
        /// <param name="cancellationToken"></param>
        /// <exception cref="InvalidOperationException">Thrown when the channel is not capturing.</exception>
        public async UniTask StopCaptureAsync(int channel = 0, CancellationToken cancellationToken = default)
        {
            if (!_channels.TryGetValue(channel, out var captureChannel))
            {
                throw new InvalidOperationException($"Capture is not in progress on channel {channel.ToString()}.");
            }

            // Insertion sort instead of List.Sort: the OrderBy this replaces was stable, so callbacks
            // with equal CallbackOrder must keep their registration order.
            var stopCallbacks = new List<ICaptureStopCallbacks>(_captureStopCallbacks);
            for (var i = 1; i < stopCallbacks.Count; i++)
            {
                var current = stopCallbacks[i];
                var j = i - 1;
                while (j >= 0 && stopCallbacks[j].CallbackOrder > current.CallbackOrder)
                {
                    stopCallbacks[j + 1] = stopCallbacks[j];
                    j--;
                }

                stopCallbacks[j + 1] = current;
            }

            foreach (var callbacks in stopCallbacks)
            {
                await callbacks.BeforeStopAsync(channel, cancellationToken);
            }

            await _channelsSemaphore.WaitAsync(cancellationToken);
            try
            {
                // Claim the channel by identity before closing, rather than by key: the lookup above ran
                // before the callbacks awaited, so another stop may have closed that channel and a later
                // start may have registered a replacement under the same key, which removing by key alone
                // would unregister while this call closes the channel it is already holding.
                if (!_channels.TryGetValue(channel, out var registeredChannel) ||
                    !ReferenceEquals(registeredChannel, captureChannel))
                {
                    Debug.LogWarning(
                        $"CaptureController: Capture is not in progress on channel {channel.ToString()}.");
                    return;
                }

                _channels.Remove(channel);

                // Close under the lock rather than before taking it: a write loop already in flight
                // must finish before the stream is closed out from under it.
                await captureChannel.CloseAsync(cancellationToken);
            }
            finally
            {
                _channelsSemaphore.Release();
            }

            captureChannel.Metadata.LastActiveSceneName = SceneManager.GetActiveScene().name;
            captureChannel.Metadata.Duration =
                Time.realtimeSinceStartup - captureChannel.Metadata.CaptureConditions.UnscaledTime;

            var finalizedMetadata = captureChannel.Metadata;
            captureChannel.Dispose();
            CaptureStopped?.Invoke(channel, finalizedMetadata);
        }

        /// <summary>
        /// Captures an action and writes it to all open channels.
        /// </summary>
        /// <param name="action"></param>
        /// <param name="takeScreenshot"></param>
        /// <param name="cancellationToken"></param>
        public async UniTask CaptureActionAsync(ReplayableAction action, bool takeScreenshot = true,
            CancellationToken cancellationToken = default)
        {
            if (!IsCapturing)
            {
                return;
            }

            // Hold the lock for the whole loop rather than enumerating a snapshot copy: a snapshot would
            // survive the mutation but still write to a channel that is already closing.
            await _channelsSemaphore.WaitAsync(cancellationToken);
            try
            {
                foreach (var channel in _channels.Values)
                {
                    await CaptureActionAsync(action, channel, takeScreenshot, cancellationToken);
                }
            }
            finally
            {
                _channelsSemaphore.Release();
            }
        }

        /// <summary>
        /// Captures an action to a specific channel only.
        /// </summary>
        /// <param name="action"></param>
        /// <param name="channel">Target channel</param>
        /// <param name="takeScreenshot"></param>
        /// <param name="cancellationToken"></param>
        public async UniTask CaptureActionAsync(ReplayableAction action, int channel, bool takeScreenshot = true,
            CancellationToken cancellationToken = default)
        {
            // Take the lock here too, not only on the all-channels overload: a close landing between the
            // lookup and the write would otherwise drop the action on the floor.
            await _channelsSemaphore.WaitAsync(cancellationToken);
            try
            {
                if (!_channels.TryGetValue(channel, out var captureChannel))
                {
                    return;
                }

                await CaptureActionAsync(action, captureChannel, takeScreenshot, cancellationToken);
            }
            finally
            {
                _channelsSemaphore.Release();
            }
        }

        private static async UniTask CaptureActionAsync(ReplayableAction action, CaptureChannel channel,
            bool takeScreenshot = true, CancellationToken cancellationToken = default)
        {
            if (action is ParallelReplayableAction parallelAction)
            {
                switch (parallelAction.ActionPhase)
                {
                    case ParallelActionPhase.Start:
                        channel.OpenParallelActionIds.Add(parallelAction.ActionId);
                        break;
                    case ParallelActionPhase.End or ParallelActionPhase.Cancel:
                        // Drop instead of writing an unpaired entry for replay to warn about: its Start was never
                        // written to this channel (captured while not capturing, in a previous capture, or before
                        // this channel started).
                        if (!channel.OpenParallelActionIds.Remove(parallelAction.ActionId))
                        {
                            return;
                        }

                        break;
                }
            }

            if (takeScreenshot && channel.Config.TakeScreenshot)
            {
                action.Screenshot = channel.Config.ScreenshotFilenameStrategy.GetFilename();

                // ReSharper disable once MethodSupportsCancellation
                ScreenshotHelper.TakeScreenshotAsync(
                        directory: channel.Config.ScreenshotDirectory,
                        filename: action.Screenshot,
                        scale: 0.01f * channel.Config.ScreenshotScalePercent)
                    .ToUniTask().Forget();
                // Note: Optimization is possible when taking screenshots across multiple channels.
                //  However, the scale must be specified differently for each channel, and the reduction effect is small.
                //  Considering that there will be at most two channels and screenshots will not be taken in the background,
                //  we decided not to optimize.
            }
            else
            {
                // Clear rather than keep the current value: the same instance is written to the other channels
                // and can be captured again, so a filename from another channel or an earlier capture would leak.
                action.Screenshot = null;
            }

            var yamlBytes = channel.Config.SerializeToBytes(action);
            await channel.WriteAsync(yamlBytes, cancellationToken);
            channel.Metadata.LastScreenshot = action.Screenshot;
            channel.UpdateProgressMessage($"Captured:\n{action.GetType().Name}"); // TODO: replace with icon
        }
    }
}
