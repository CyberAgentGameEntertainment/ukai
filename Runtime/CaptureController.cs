// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Internals;
using Ukai.ReplayableActions;
using Ukai.UI;
using TestHelper.RuntimeInternals;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ukai
{
    /// <summary>
    /// Capturing user operations.
    /// </summary>
    public sealed class CaptureController : IDisposable
    {
        private static CaptureController s_instance;

        /// <summary>
        /// Singleton instance.
        /// </summary>
        public static CaptureController Instance => s_instance ??= new CaptureController();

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

        private readonly SemaphoreSlim _channelsSemaphore = new SemaphoreSlim(1, 1);
        private readonly Dictionary<int, CaptureChannel> _channels = new Dictionary<int, CaptureChannel>();
        private readonly SceneEventCapturer _sceneEventCapturer = new SceneEventCapturer();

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
            if (_captureStartCallbacks.Contains(callbacks))
            {
                _captureStartCallbacks.Remove(callbacks);
            }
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
            if (_captureStopCallbacks.Contains(callbacks))
            {
                _captureStopCallbacks.Remove(callbacks);
            }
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
        /// Disposing channel resources.
        /// </summary>
        public void Dispose()
        {
            foreach (var channel in _channels.Values)
            {
                channel.Dispose();
            }

            _channels.Clear();
            _channelsSemaphore.Dispose();
            _sceneEventCapturer?.Dispose();
        }

        /// <summary>
        /// Starts capturing with show <see cref="CaptureDialog"/>.
        /// </summary>
        /// <param name="config">Capture configurations.</param>
        /// <param name="cancellationToken">A token to observe while waiting for the task to complete.</param>
        /// <returns>A task that represents the asynchronous start capture operation.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a capture is already in progress or if a replay is currently active.
        /// </exception>
        public async UniTask StartCaptureWithDialogAsync(CaptureConfig config,
            CancellationToken cancellationToken = default)
        {
            if (_channels.ContainsKey(config.Channel))
            {
                throw new InvalidOperationException($"Capture is already in progress on channel {config.Channel}.");
            }

            if (ReplayController.Instance.IsReplaying)
            {
                throw new InvalidOperationException("Replay is in progress.");
            }

            using var captureDialog = new CaptureDialog(config);
            await captureDialog.ShowDialogAsync();
            if (captureDialog.IsCanceled)
            {
                return;
            }

            await StartCaptureAsync(config, cancellationToken);
        }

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
        public async UniTask StartCaptureAsync(CaptureConfig config, CancellationToken cancellationToken = default)
        {
            if (_channels.ContainsKey(config.Channel))
            {
                throw new InvalidOperationException($"Capture is already in progress on channel {config.Channel}.");
            }

            if (ReplayController.Instance.IsReplaying)
            {
                throw new InvalidOperationException("Replay is in progress.");
            }

            // Create and initialize with stop callback
            var channel = new CaptureChannel(config);
            channel.Initialize(() =>
            {
                // ReSharper disable once MethodSupportsCancellation
                Instance.StopCaptureAsync(config.Channel).Forget();
            });

            // Add to dictionary (thread-safe)
            try
            {
                await _channelsSemaphore.WaitAsync(cancellationToken);
                _channels.Add(config.Channel, channel);
            }
            finally
            {
                _channelsSemaphore.Release();
            }

            // Write initial action to this channel only
            var initAction = new InitializeAction(1D);
            await CaptureActionAsync(initAction, channel, true, cancellationToken);
            channel.Metadata.CaptureConditions = initAction;

            // Start capture callbacks
            foreach (var callbacks in _captureStartCallbacks.OrderBy(x => x.CallbackOrder))
            {
                await callbacks.AfterStartAsync(config.Channel, cancellationToken); // only for this channel
            }
        }

        /// <summary>
        /// Stops capturing on the specified channel.
        /// </summary>
        /// <param name="channel">Channel number to stop</param>
        /// <param name="cancellationToken"></param>
        /// <exception cref="InvalidOperationException"></exception>
        public async UniTask StopCaptureAsync(int channel = 0, CancellationToken cancellationToken = default)
        {
            if (!_channels.TryGetValue(channel, out var captureChannel))
            {
                throw new InvalidOperationException($"Capture is not in progress on channel {channel}.");
            }

            // Stop capture callbacks
            foreach (var callbacks in _captureStopCallbacks.OrderBy(x => x.CallbackOrder))
            {
                await callbacks.BeforeStopAsync(channel, cancellationToken); // only for this channel
            }

            await captureChannel.CloseAsync(cancellationToken);

            // Remove from dictionary (thread-safe)
            try
            {
                await _channelsSemaphore.WaitAsync(cancellationToken);
                _channels.Remove(channel);
            }
            finally
            {
                _channelsSemaphore.Release();
            }

            if (!captureChannel.Config.ShowMetadataDialog)
            {
                captureChannel.Dispose();
                return;
            }

            captureChannel.Metadata.LastActiveSceneName = SceneManager.GetActiveScene().name;
            captureChannel.Metadata.Duration =
                Time.realtimeSinceStartup - captureChannel.Metadata.CaptureConditions.UnscaledTime;

            using var metaDialog = new MetadataDialog(captureChannel.Metadata, captureChannel.Config);
            await metaDialog.ShowDialogAsync(cancellationToken);
            // Note: write metadata and upload yaml, metadata, screenshots in MetadataDialog

            captureChannel.Dispose();
        }

        /// <summary>
        /// Captures an action and writes it to all open channels.
        /// </summary>
        /// <param name="action"></param>
        /// <param name="takeScreenshot"></param>
        /// <param name="cancellationToken"></param>
        public async UniTask CaptureActionAsync(IReplayableAction action, bool takeScreenshot = true,
            CancellationToken cancellationToken = default)
        {
            if (!IsCapturing)
            {
                return;
            }

            foreach (var channel in _channels.Values)
            {
                await CaptureActionAsync(action, channel, takeScreenshot, cancellationToken);
            }
        }

        /// <summary>
        /// Captures an action to a specific channel only.
        /// </summary>
        /// <param name="action"></param>
        /// <param name="channel">Target channel</param>
        /// <param name="takeScreenshot"></param>
        /// <param name="cancellationToken"></param>
        public async UniTask CaptureActionAsync(IReplayableAction action, int channel, bool takeScreenshot = true,
            CancellationToken cancellationToken = default)
        {
            if (!IsCapturing)
            {
                return;
            }

            var captureChannel = _channels.Values.First(x => x.Config.Channel == channel);
            await CaptureActionAsync(action, captureChannel, takeScreenshot, cancellationToken);
        }

        private static async UniTask CaptureActionAsync(IReplayableAction action, CaptureChannel channel,
            bool takeScreenshot = true, CancellationToken cancellationToken = default)
        {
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

            var yaml = channel.Config.GetOrCreateSerializer().Serialize(action); // Note: YamlDotNetでは型（Action）を指定しないこと
            var yamlBytes = Encoding.UTF8.GetBytes(yaml);

            await channel.WriteAsync(yamlBytes, cancellationToken);
            channel.Metadata.LastScreenshot = action.Screenshot;
            channel.UpdateProgressMessage($"Captured:\n{action.GetType().Name}"); // TODO: replace with icon
        }
    }
}
