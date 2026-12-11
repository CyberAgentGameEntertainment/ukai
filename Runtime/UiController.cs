// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Datastore;
using Ukai.Internals;
using Ukai.UI;
using UnityEngine;

namespace Ukai
{
    /// <summary>
    /// State-machine controller that owns the Ukai runtime UI flow.
    /// </summary>
    public sealed class UiController
    {
        /// <summary>
        /// State of the UI flow.
        /// </summary>
        /// <remarks>
        /// State transition diagram:
        /// <code>
        /// stateDiagram-v2
        ///     [*] --> CaptureDialog : OpenCaptureDialogAsync
        ///     [*] --> ReplayDialog : OpenReplayDialogAsync
        ///     [*] --> ManageDialog : OpenManageDialogAsync
        ///     CaptureDialog --> Capturing : Start
        ///     CaptureDialog --> Exit : Close
        ///     Capturing --> MetadataAfterCapture : Stop
        ///     MetadataAfterCapture --> ReplayDialog : Save and Replay
        ///     MetadataAfterCapture --> Exit : Save / Cancel(confirm)
        ///     ReplayDialog --> Replaying : Start
        ///     ReplayDialog --> MetadataFromReplay : Edit Metadata
        ///     ReplayDialog --> Exit : Close
        ///     Replaying --> ReplayDialog : Completed / Stop / Exception
        ///     MetadataFromReplay --> ReplayDialog : Save / Cancel
        ///     ManageDialog --> MetadataFromManage : Edit
        ///     ManageDialog --> Exit : Close
        ///     MetadataFromManage --> ManageDialog : Save / Cancel
        ///     Exit --> [*]
        /// </code>
        /// Note: <c>Save and Replay</c> runs the replay flow nested in the capture flow; the capture flow exits when the replay flow exits.
        /// </remarks>
        private enum UiState
        {
            CaptureDialog,        // showing the capture dialog. next: start to `Capturing`, or close to `Exit`
            Capturing,            // capturing user operations until the capture is stopped. next: `MetadataAfterCapture`
            MetadataAfterCapture, // editing the metadata of the new captured data. next: save and replay to `ReplayDialog`, save or cancel (delete data) to `Exit`
            ReplayDialog,         // showing the replay dialog. next: start to `Replaying`, edit metadata to `MetadataFromReplay`, or close to `Exit`
            Replaying,            // replaying the selected captured data until completed, stopped, or failed. next: `ReplayDialog`
            MetadataFromReplay,   // editing the metadata of the captured data selected in the replay dialog. next: `ReplayDialog`
            ManageDialog,         // showing the manage dialog. next: edit to `MetadataFromManage`, or close to `Exit`
            MetadataFromManage,   // editing the metadata of the captured data selected in the manage dialog. next: `ManageDialog`
            Exit,                 // terminal state; the flow ends
        }

        private static UiController? s_instance;

        /// <summary>
        /// Singleton instance.
        /// </summary>
        public static UiController Instance => s_instance ??= new UiController();

        internal static void DisposeInstance()
        {
            s_instance = null;
        }

        /// <summary>
        /// True while an <c>Open*Async</c> call is in progress.
        /// </summary>
        public bool IsRunning { get; private set; }

        private UiController() { }

        /// <summary>
        /// Opens the capture dialog and drives the capture flow.
        /// </summary>
        public async Awaitable OpenCaptureDialogAsync(Config config,
            CancellationToken cancellationToken = default)
        {
            await RunExclusiveAsync(RunCaptureFlowAsync, config, cancellationToken);
        }

        /// <summary>
        /// Opens the manage dialog and drives the manage flow.
        /// </summary>
        public async Awaitable OpenManageDialogAsync(Config config,
            CancellationToken cancellationToken = default)
        {
            await RunExclusiveAsync(RunManageFlowAsync, config, cancellationToken);
        }

        /// <summary>
        /// Opens the replay dialog and drives the replay flow.
        /// </summary>
        public async Awaitable OpenReplayDialogAsync(Config config,
            CancellationToken cancellationToken = default)
        {
            await RunExclusiveAsync(RunReplayFlowAsync, config, cancellationToken);
        }

        /// <summary>
        /// Opens the device name dialog. Its Save button is disabled when
        /// <see cref="Config.Backend"/> is unset; the dialog can still be closed with Cancel.
        /// </summary>
        public async Awaitable OpenDeviceNameDialogAsync(Config config,
            CancellationToken cancellationToken = default)
        {
            await RunExclusiveAsync(RunDeviceNameFlowAsync, config, cancellationToken);
        }

        /// <summary>
        /// Opens the download dialog. Its Search and Download buttons are disabled when
        /// <see cref="Config.Backend"/> is unset; the dialog can still be closed with Close.
        /// </summary>
        public async Awaitable OpenDownloadDialogAsync(Config config,
            CancellationToken cancellationToken = default)
        {
            await RunExclusiveAsync(RunDownloadFlowAsync, config, cancellationToken);
        }

        private async UniTask RunExclusiveAsync(Func<Config, CancellationToken, UniTask> flow,
            Config config, CancellationToken cancellationToken)
        {
            if (IsRunning)
            {
                throw new InvalidOperationException("UiController is already running.");
            }

            IsRunning = true;
            try
            {
                await flow(config, cancellationToken);
            }
            finally
            {
                IsRunning = false;
            }
        }

        private async UniTask RunCaptureFlowAsync(Config config, CancellationToken cancellationToken)
        {
            var state = UiState.CaptureDialog;
            Metadata? capturedMetadata = null;

            while (state != UiState.Exit)
            {
                cancellationToken.ThrowIfCancellationRequested();

                switch (state)
                {
                    case UiState.CaptureDialog:
                        {
                            using var dialog = new CaptureDialog(config);
                            var result = await dialog.ShowDialogAsync(cancellationToken);
                            state = result == CaptureDialogResult.Start ? UiState.Capturing : UiState.Exit;
                            break;
                        }

                    case UiState.Capturing:
                        {
                            capturedMetadata = await DoCaptureAsync(config, cancellationToken);
                            state = UiState.MetadataAfterCapture;
                            break;
                        }

                    case UiState.MetadataAfterCapture:
                        {
                            using var dialog = new MetadataDialog(capturedMetadata ?? new Metadata(), config,
                                MetadataDialogMode.New);
                            var result = await dialog.ShowDialogAsync(cancellationToken);
                            if (result == MetadataDialogResult.SaveAndReplay)
                            {
                                config.CaptureDataDirectory = Path.GetDirectoryName(config.FilePath) ?? string.Empty;
                                await RunReplayFlowAsync(config, cancellationToken);
                            }
                            else if (result == MetadataDialogResult.Cancel)
                            {
                                CapturedDataStore.Delete(config);
                            }

                            state = UiState.Exit;
                            break;
                        }

                    case UiState.ReplayDialog:
                    case UiState.Replaying:
                    case UiState.MetadataFromReplay:
                    case UiState.ManageDialog:
                    case UiState.MetadataFromManage:
                    case UiState.Exit:
                    default:
                        throw new InvalidOperationException($"Unexpected state in capture flow: {state.ToString()}");
                }
            }
        }

        private static async UniTask<Metadata> DoCaptureAsync(Config config, CancellationToken cancellationToken)
        {
            var completionSource = new UniTaskCompletionSource<Metadata>();

            void OnCaptureStopped(int ch, Metadata meta)
            {
                if (ch == config.Channel) completionSource.TrySetResult(meta);
            }

            CaptureController.Instance.CaptureStopped += OnCaptureStopped;
            try
            {
                await CaptureController.Instance.StartCaptureAsync(config, cancellationToken);
                return await completionSource.Task;
            }
            finally
            {
                CaptureController.Instance.CaptureStopped -= OnCaptureStopped;
            }
        }

        private async UniTask RunManageFlowAsync(Config config, CancellationToken cancellationToken)
        {
            var state = UiState.ManageDialog;

            while (state != UiState.Exit)
            {
                cancellationToken.ThrowIfCancellationRequested();

                switch (state)
                {
                    case UiState.ManageDialog:
                        {
                            using var dialog = new ManageDialog(config);
                            var result = await dialog.ShowDialogAsync(cancellationToken);
                            state = result == ManageDialogResult.Edit ? UiState.MetadataFromManage : UiState.Exit;
                            break;
                        }

                    case UiState.MetadataFromManage:
                        {
                            var yamlEntity = new YamlEntity(config.FilePath, config.MetadataPath, config);
                            using var dialog = new MetadataDialog(yamlEntity.Metadata, config);
                            await dialog.ShowDialogAsync(cancellationToken);
                            state = UiState.ManageDialog;
                            break;
                        }

                    case UiState.CaptureDialog:
                    case UiState.Capturing:
                    case UiState.MetadataAfterCapture:
                    case UiState.ReplayDialog:
                    case UiState.Replaying:
                    case UiState.MetadataFromReplay:
                    case UiState.Exit:
                    default:
                        throw new InvalidOperationException($"Unexpected state in manage flow: {state.ToString()}");
                }
            }
        }

        private async UniTask RunReplayFlowAsync(Config config, CancellationToken cancellationToken)
        {
            var state = UiState.ReplayDialog;

            while (state != UiState.Exit)
            {
                cancellationToken.ThrowIfCancellationRequested();

                switch (state)
                {
                    case UiState.ReplayDialog:
                        {
                            using var dialog = new ReplayDialog(config);
                            var result = await dialog.ShowDialogAsync(cancellationToken);
                            state = result switch
                            {
                                ReplayDialogResult.Start => UiState.Replaying,
                                ReplayDialogResult.EditMetadata => UiState.MetadataFromReplay,
                                _ => UiState.Exit,
                            };
                            break;
                        }

                    case UiState.Replaying:
                        {
                            await DoReplayAsync(config, cancellationToken);
                            state = UiState.ReplayDialog;
                            break;
                        }

                    case UiState.MetadataFromReplay:
                        {
                            var yamlEntity = new YamlEntity(config.FilePath, config.MetadataPath, config);
                            using var dialog = new MetadataDialog(yamlEntity.Metadata, config);
                            await dialog.ShowDialogAsync(cancellationToken);
                            state = UiState.ReplayDialog;
                            break;
                        }

                    case UiState.CaptureDialog:
                    case UiState.Capturing:
                    case UiState.MetadataAfterCapture:
                    case UiState.ManageDialog:
                    case UiState.MetadataFromManage:
                    case UiState.Exit:
                    default:
                        throw new InvalidOperationException($"Unexpected state in replay flow: {state.ToString()}");
                }
            }
        }

        private static async UniTask RunDeviceNameFlowAsync(Config config, CancellationToken cancellationToken)
        {
            using var dialog = new DeviceNameDialog(config);
            await dialog.ShowDialogAsync(cancellationToken);
        }

        private static async UniTask RunDownloadFlowAsync(Config config, CancellationToken cancellationToken)
        {
            using var dialog = new DownloadDialog(config);
            await dialog.ShowDialogAsync(cancellationToken);
        }

        private static async UniTask DoReplayAsync(Config config, CancellationToken cancellationToken)
        {
            try
            {
                await ReplayController.Instance.StartReplayAsync(config, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Stop-button cancel: return to ReplayDialog
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
