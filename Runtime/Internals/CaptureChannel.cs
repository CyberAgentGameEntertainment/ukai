// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.UI;

namespace Ukai.Internals
{
    /// <summary>
    /// Represents a single capture channel with its own stream and metadata.
    /// </summary>
    internal sealed class CaptureChannel : IDisposable
    {
        private static readonly ReadOnlyMemory<byte> s_yamlDocumentSeparator = new(Encoding.UTF8.GetBytes("---\n"));

        private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);
        private FileStream? _stream;
        private CapturingWindow? _capturingWindow;

        /// <summary>
        /// Configuration for this channel.
        /// </summary>
        public Config Config { get; }

        /// <summary>
        /// Metadata for this channel's capture session.
        /// </summary>
        internal Metadata Metadata { get; } = new Metadata();

        // ActionIds of the Start entries written to this channel whose End or Cancel entry has not been written yet.
        private readonly HashSet<uint> _openParallelActionIds = new();

        /// <summary>
        /// Constructor for CaptureChannel.
        /// </summary>
        /// <param name="config">Capture configuration.</param>
        public CaptureChannel(Config config)
        {
            Config = config;
        }

        /// <summary>
        /// Initialize the channel with metadata and create the file stream.
        /// </summary>
        /// <param name="stopButtonCallback">Callback to invoke when the stop button is clicked.</param>
        [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP003:Dispose previous before re-assigning")]
        public void Initialize(Action stopButtonCallback)
        {
            if (!Directory.Exists(Config.OutputDirectory))
            {
                Directory.CreateDirectory(Config.OutputDirectory);
            }

            if (!Directory.Exists(Config.ScreenshotDirectory))
            {
                Directory.CreateDirectory(Config.ScreenshotDirectory);
            }

            _stream = new FileStream(Config.OutputPath, FileMode.Create, FileAccess.Write, FileShare.None);

            if (Config.ShowCapturingWindow)
            {
                _capturingWindow = new CapturingWindow(stopButtonCallback, Config.CanvasSortingOrder);
                _capturingWindow.ProgressMessage = "Capturing...";
            }
        }

        /// <summary>
        /// Pair a parallel action entry with the entries written to this channel.
        /// </summary>
        /// <param name="action">Parallel action to be written.</param>
        /// <returns><c>false</c> if the action is an <c>End</c> or <c>Cancel</c> entry whose <c>Start</c> entry was not written to this channel</returns>
        public bool TryPairParallelAction(ParallelReplayableAction action)
        {
            switch (action.ActionPhase)
            {
                case ParallelActionPhase.Start:
                    _openParallelActionIds.Add(action.ActionId);
                    return true;
                case ParallelActionPhase.End or ParallelActionPhase.Cancel:
                    return _openParallelActionIds.Remove(action.ActionId);
                default:
                    return true;
            }
        }

        /// <summary>
        /// Write YAML action to the stream.
        /// </summary>
        /// <param name="yamlBytes">Serialized YAML bytes.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public async UniTask WriteAsync(byte[] yamlBytes, CancellationToken cancellationToken)
        {
            var acquired = false;
            try
            {
                await _semaphore.WaitAsync(cancellationToken);
                acquired = true;
                if (_stream == null) return;
                // Write synchronously rather than with WriteAsync/FlushAsync: each awaited stream Task resumes
                // through UnitySynchronizationContext on a later frame, so a capturer awaiting this call (e.g.,
                // before passing a click on) lags several frames for a single small YAML document.
                _stream.Write(s_yamlDocumentSeparator.Span);
                _stream.Write(yamlBytes);
                _stream.Flush();
                Metadata.ActionCount++;
            }
            catch (ObjectDisposedException) { }
            finally
            {
                if (acquired)
                {
                    try { _semaphore.Release(); }
                    catch (ObjectDisposedException) { }
                }
            }
        }

        /// <summary>
        /// Update the progress window message.
        /// </summary>
        /// <param name="message">Progress message.</param>
        public void UpdateProgressMessage(string message)
        {
            if (_capturingWindow != null)
            {
                _capturingWindow.ProgressMessage = message;
            }
        }

        /// <summary>
        /// Close the stream and dispose progress window.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        public async UniTask CloseAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _semaphore.WaitAsync(cancellationToken);
                if (_stream != null)
                {
                    await _stream.FlushAsync(cancellationToken);
                    _stream.Close();
                    await _stream.DisposeAsync();
                    _stream = null;
                }
            }
            finally
            {
                _semaphore.Release();
            }

            _capturingWindow?.Dispose();
            _capturingWindow = null;
        }

        /// <summary>
        /// Dispose resources.
        /// </summary>
        public void Dispose()
        {
            if (_stream != null)
            {
                _stream.Flush();
                _stream.Close();
                _stream.Dispose();
                _stream = null;
            }

            _semaphore.Dispose();
            _capturingWindow?.Dispose();
        }
    }
}
