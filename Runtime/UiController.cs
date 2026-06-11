// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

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
    internal enum UiState
    {
        CaptureDialog, Capturing, MetadataAfterCapture,
        ReplayDialog, Replaying, MetadataFromReplay,
        ManageDialog, MetadataFromManage,
        Exit,
    }

    /// <summary>
    /// State-machine controller that owns the Ukai runtime UI flow.
    /// </summary>
    public sealed class UiController
    {
        private static UiController s_instance;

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
        public async UniTask OpenCaptureDialogAsync(Config config,
            CancellationToken cancellationToken = default)
        {
            if (IsRunning)
            {
                throw new InvalidOperationException("UiController is already running.");
            }

            IsRunning = true;
            try
            {
                await RunCaptureFlowAsync(config, cancellationToken);
            }
            finally
            {
                IsRunning = false;
            }
        }

        /// <summary>
        /// Opens the manage dialog and drives the manage flow.
        /// </summary>
        public async UniTask OpenManageDialogAsync(Config config,
            CancellationToken cancellationToken = default)
        {
            if (IsRunning)
            {
                throw new InvalidOperationException("UiController is already running.");
            }

            IsRunning = true;
            try
            {
                await RunManageFlowAsync(config, cancellationToken);
            }
            finally
            {
                IsRunning = false;
            }
        }

        /// <summary>
        /// Opens the replay dialog and drives the replay flow.
        /// </summary>
        public async UniTask OpenReplayDialogAsync(Config config,
            CancellationToken cancellationToken = default)
        {
            if (IsRunning)
            {
                throw new InvalidOperationException("UiController is already running.");
            }

            IsRunning = true;
            try
            {
                await RunReplayFlowAsync(config, cancellationToken);
            }
            finally
            {
                IsRunning = false;
            }
        }

        private async UniTask RunCaptureFlowAsync(Config config, CancellationToken cancellationToken)
        {
            var state = UiState.CaptureDialog;
            Metadata capturedMetadata = null;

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
                        var completionSource = new UniTaskCompletionSource<Metadata>();
                        void OnCaptureStopped(int ch, Metadata meta)
                        {
                            if (ch == config.Channel) completionSource.TrySetResult(meta);
                        }

                        CaptureController.Instance.CaptureStopped += OnCaptureStopped;
                        try
                        {
                            await CaptureController.Instance.StartCaptureAsync(config, cancellationToken);
                            capturedMetadata = await completionSource.Task;
                        }
                        finally
                        {
                            CaptureController.Instance.CaptureStopped -= OnCaptureStopped;
                        }

                        state = UiState.MetadataAfterCapture;
                        break;
                    }

                    case UiState.MetadataAfterCapture:
                    {
                        using var dialog = new MetadataDialog(capturedMetadata ?? new Metadata(), config,
                            MetadataDialogMode.AfterCapture);
                        var result = await dialog.ShowDialogAsync(cancellationToken);
                        if (result == MetadataDialogResult.SaveAndReplay)
                        {
                            config.DirectoryPath = Path.GetDirectoryName(config.FilePath);
                            await RunReplayFlowAsync(config, cancellationToken);
                        }
                        else if (result == MetadataDialogResult.Cancel)
                        {
                            CapturedDataStore.Delete(config);
                        }
                        state = UiState.Exit;
                        break;
                    }

                    default:
                        state = UiState.Exit;
                        break;
                }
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
                        using var dialog = new MetadataDialog(yamlEntity.Metadata, config,
                            MetadataDialogMode.FromManage);
                        await dialog.ShowDialogAsync(cancellationToken);
                        state = UiState.ManageDialog;
                        break;
                    }

                    default:
                        state = UiState.Exit;
                        break;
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

                        state = UiState.ReplayDialog;
                        break;
                    }

                    case UiState.MetadataFromReplay:
                    {
                        var yamlEntity = new YamlEntity(config.FilePath, config.MetadataPath, config);
                        using var dialog = new MetadataDialog(yamlEntity.Metadata, config,
                            MetadataDialogMode.FromReplay);
                        await dialog.ShowDialogAsync(cancellationToken);
                        state = UiState.ReplayDialog;
                        break;
                    }

                    default:
                        state = UiState.Exit;
                        break;
                }
            }
        }
    }
}
