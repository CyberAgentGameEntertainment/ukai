// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Components;
using Ukai.Internals;
using Ukai.ReplayableActions;
using Ukai.UI;
using Ukai.Visualizers;
using TestHelper.UI;
using TestHelper.UI.Strategies;
using TestHelper.UI.Visualizers;
using UnityEngine;

namespace Ukai
{
    /// <summary>
    /// Auto replay captured actions.
    /// </summary>
    public sealed class ReplayController : IReplayStateController, IDisposable
    {
        private static ReplayController s_instance;

        /// <summary>
        /// Singleton instance.
        /// </summary>
        public static ReplayController Instance => s_instance ??= new ReplayController();

        internal static void DisposeInstance()
        {
            s_instance?.Dispose();
            s_instance = null;
        }

        /// <summary>
        /// Current replay state.
        /// </summary>
        public ReplayState State { get; private set; } = ReplayState.Stopped;

        /// <summary>
        /// True if the capture is in progress.
        /// </summary>
        public bool IsReplaying => State != ReplayState.Stopped;

        /// <summary>
        /// Replaying configurations.
        /// </summary>
        [SuppressMessage("ReSharper", "MemberCanBePrivate.Global")]         // reference from ReplayableActions
        [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global")] // reference from ReplayableActions
        public ReplayConfig Config { get; private set; }

        /// <summary>
        /// <see cref="GameObjectFinder"/> that used in ReplayActions.
        /// </summary>
        public GameObjectFinder Finder { get; private set; }

        /// <summary>
        /// Pool of <c>IOperator</c> that used in ReplayActions.
        /// </summary>
        public OperatorPool OperatorPool { get; private set; }

        /// <summary>
        /// Visualizer used in <see cref="MovementReplayer"/>.
        /// </summary>
        public IMovementVisualizer MovementVisualizer { get; private set; }

        /// <summary>
        /// Logger in replay operation set if you need.
        /// </summary>
        public ILogger Logger { get; private set; }

        /// <summary>
        /// Verbose logger in replay operation set if you need.
        /// </summary>
        public ILogger VerboseLogger { get; private set; }

        /// <summary>
        /// Take screenshot in replay operation set if you need.
        /// </summary>
        [Obsolete("ScreenshotOptions is moved to ReplayConfig.", true)]
        public ScreenshotOptions ScreenshotOptions { get; private set; } = null;

        private ActionSequenceWindow _actionSequenceWindow;
        private IVisualizer _uguiVisualizer; // for dispose

        private CancellationTokenSource _cancelByStopButtonTokenSource;
        private InitializeAction _initialCondition;
        private float _screenLongSideRatio;
        private float _screenShortSideRatio;

        internal InitializeAction InitialCondition
        {
            get => _initialCondition;
            set
            {
                _initialCondition = value;
                var capturedLongSide = Math.Max(value.ScreenWidth, value.ScreenHeight);
                var capturedShortSide = Math.Min(value.ScreenWidth, value.ScreenHeight);
                var currentLongSide = Math.Max(Screen.width, Screen.height);
                var currentShortSide = Math.Min(Screen.width, Screen.height);
                _screenLongSideRatio = (float)currentLongSide / capturedLongSide;
                _screenShortSideRatio = (float)currentShortSide / capturedShortSide;
            }
        }
        // Set by InitializeAction.ReplayActionAsync() from the first document in the YAML file.

        /// <inheritdoc/>
        public void Dispose()
        {
            _cancelByStopButtonTokenSource?.Dispose();
            _actionSequenceWindow?.Dispose();
            (_uguiVisualizer as IDisposable)?.Dispose();
        }

        /// <summary>
        /// Screen position that calculated based on the screen resolution ratio at capture and playback.
        /// </summary>
        public Vector2 GetScaledScreenPosition(Vector2 capturedPosition)
        {
            var widthRatio = Screen.width >= Screen.height ? _screenLongSideRatio : _screenShortSideRatio;
            var heightRatio = Screen.height >= Screen.width ? _screenLongSideRatio : _screenShortSideRatio;
            return new Vector2(capturedPosition.x * widthRatio, capturedPosition.y * heightRatio);
        }

        /// <summary>
        /// Start replaying with <see cref="ReplayDialog"/>.
        /// </summary>
        /// <param name="config">Replay configurations.</param>
        /// <param name="cancellationToken">A token to observe while waiting for the task to complete.</param>
        /// <exception cref="InvalidOperationException"></exception>
        public async UniTask StartReplayWithDialogAsync(ReplayConfig config,
            CancellationToken cancellationToken = default)
        {
            if (IsReplaying)
            {
                throw new InvalidOperationException("Replay is already in progress.");
            }

            if (CaptureController.Instance.IsCapturing)
            {
                throw new InvalidOperationException("Capture is in progress.");
            }

            using var replayDialog = new ReplayDialog(config);
            await replayDialog.ShowDialogAsync();
            if (replayDialog.IsCanceled)
            {
                return;
            }

            await StartReplayAsync(config, cancellationToken);
        }

        /// <summary>
        /// Start replaying captured actions.
        /// </summary>
        /// <param name="config">Replay configurations.</param>
        /// <param name="cancellationToken">A token to observe while waiting for the task to complete.</param>
        /// <exception cref="InvalidOperationException"></exception>
        public async UniTask StartReplayAsync(ReplayConfig config, CancellationToken cancellationToken = default)
        {
            if (IsReplaying)
            {
                throw new InvalidOperationException("Replay is already in progress.");
            }

            if (CaptureController.Instance.IsCapturing)
            {
                throw new InvalidOperationException("Capture is in progress.");
            }

            _cancelByStopButtonTokenSource?.Dispose();
            _cancelByStopButtonTokenSource = new CancellationTokenSource();
            using var linkedTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,
                _cancelByStopButtonTokenSource.Token);

            using var yamlReader = new YamlReader(config);

            var fastReplayController = config.FastReplay
                ? new FastReplayController(config.FastReplayActionCount, config.FastReplayTimeScale)
                : null;

            _actionSequenceWindow?.Dispose();
            _actionSequenceWindow = config.ShowActionSequenceWindow
                ? new ActionSequenceWindow(yamlReader.ReadForwardQueue, config, this)
                : null;

            try
            {
                SetupTools(config);

                VerboseLogger?.Log(nameof(ReplayController), $"State transition: {State} to {ReplayState.Replaying}");
                State = ReplayState.Replaying;

                var delayer = new Delayer(config.DelayMode, this, _actionSequenceWindow);
                var parallelActionTasks = new Dictionary<int, UniTask>();

                while (true)
                {
                    yamlReader.ReadForward();
                    if (yamlReader.ReadForwardQueue.Count == 0)
                    {
                        break;
                    }

                    if (_actionSequenceWindow != null) // Note: must be after `ReadForward()` and before `Dequeue()`
                    {
                        await _actionSequenceWindow.NextActionAsync();
                    }

                    var action = yamlReader.ReadForwardQueue.Dequeue();
                    if (VerboseLogger != null)
                    {
                        var yaml = Config.SerializeToString<IReplayableAction>(action);
                        VerboseLogger.Log(nameof(ReplayController), $"Next action:\n{yaml}");
                    }

                    fastReplayController?.NextAction();

                    await delayer.WaitForNextActionAsync(action, linkedTokenSource.Token);

                    if (action is IParallelReplayableAction parallelAction)
                    {
                        await ReplayParallelActionAsync(parallelAction, parallelActionTasks, linkedTokenSource);
                    }
                    else
                    {
                        await ReplayActionAsync(action, linkedTokenSource.Token);
                    }
                }

                VerboseLogger?.Log(nameof(ReplayController), $"Replay completed.");
                // TODO: lingering
            }
            catch (OperationCanceledException)
            {
                VerboseLogger?.Log(nameof(ReplayController), "Task canceled, stopping replay.");
                throw;
            }
            catch (Exception e)
            {
                VerboseLogger?.Log(nameof(ReplayController),
                    $"Unexpected exception occurred, stopping replay. Exception: {e.Message}");
                throw;
            }
            finally
            {
                MovementVisualizer?.ClearDestinationAndPath();
                fastReplayController?.RevertTimeScale();
                _actionSequenceWindow?.Dispose();
                _cancelByStopButtonTokenSource?.Dispose();
                _cancelByStopButtonTokenSource = null;

                VerboseLogger?.Log(nameof(ReplayController), $"State transition: {State} to {ReplayState.Stopped}");
                State = ReplayState.Stopped;
            }
        }

        private async UniTask ReplayActionAsync(IReplayableAction action, CancellationToken cancellationToken)
        {
            while (true)
            {
                try
                {
                    await action.ReplayActionAsync(this, cancellationToken);

                    if (State == ReplayState.Retrying)
                    {
                        RetryCompleted();
                    }

                    break; // completed successfully
                }
                catch (OperationCanceledException)
                {
                    throw; // stop replaying
                }
                catch (Exception e)
                {
                    var yaml = Config.SerializeToString<IReplayableAction>(action);
                    Logger.LogWarning(nameof(ReplayController), $"Not completed action: {e.Message}\n{yaml}");

                    if (_actionSequenceWindow == null)
                    {
                        Logger.LogWarning(nameof(ReplayController),
                            "Rethrowing the exception because ActionSequenceWindow is not enabled. "
                            + "Enable ShowActionSequenceWindow in ReplayConfig to retry or skip failed actions.");
                        throw;
                    }

                    if (Config.LogException)
                    {
                        Logger.LogException(e);
                    }

                    OnError(e, action);
                }

                // wait for user action: skip or retry
                await UniTask.WaitWhile(() => State == ReplayState.PausedOnError, cancellationToken: cancellationToken);

                if (State != ReplayState.Retrying)
                {
                    break; // skip errored action, exit the retry loop
                }
            }
        }

        private async UniTask ReplayParallelActionAsync(IParallelReplayableAction parallelAction,
            Dictionary<int, UniTask> parallelActionTasks, CancellationTokenSource linkedTokenSource)
        {
            if (parallelAction.Invalid)
            {
                return;
            }

            switch (parallelAction.ActionPhase)
            {
                case ParallelActionPhase.Start:
                    var task = parallelAction.ReplayActionAsync(this, linkedTokenSource.Token);
                    parallelActionTasks[parallelAction.ActionId] = task;
                    break;

                case ParallelActionPhase.End:
                    if (parallelActionTasks.TryGetValue(parallelAction.ActionId, out var startedTask))
                    {
                        try
                        {
                            await startedTask;
                        }
                        catch (OperationCanceledException)
                        {
                            throw; // stop replaying
                        }
                        catch (Exception e)
                        {
                            OnError(e, parallelAction);
                            // Note: when an exception is thrown in ReplayActionAsync method of parallel action,
                            //  it will occur at the time of await.
                        }
                        finally
                        {
                            parallelActionTasks.Remove(parallelAction.ActionId);
                        }
                    }

                    break;
                case ParallelActionPhase.Cancel:
                    return;

                case ParallelActionPhase.NotInitialized:
                default:
                    throw new ArgumentOutOfRangeException(nameof(IParallelReplayableAction.ActionPhase),
                        parallelAction.ActionPhase, "Invalid value in ParallelActionPhase enum.");
            }
        }

        internal void SetupTools(ReplayConfig config)
        {
            Config = config;

            Logger = config.Logger ?? Debug.unityLogger;
            VerboseLogger = config.Verbose ? Logger : null;

            MovementVisualizer = config.Visualiser ? config.MovementVisualizer ?? new DebugMovementVisualizer() : null;

            (_uguiVisualizer as IDisposable)?.Dispose();
            _uguiVisualizer = config.Visualiser ? config.UguiVisualizer ?? new DefaultDebugVisualizer() : null;

            var getScreenPoint = config.FinderGetScreenPoint ?? DefaultScreenPointStrategy.GetScreenPoint;
            var reachableStrategy = new DefaultReachableStrategy(getScreenPoint, config.Verbose ? Logger : null);

            Finder = new GameObjectFinder(
                timeoutSeconds: Math.Max(InitialCondition.TimeoutSeconds, config.TimeoutSeconds),
                reachableStrategy: reachableStrategy,
                isInteractable: config.FinderIsInteractable ?? DefaultComponentInteractableStrategy.IsInteractable,
                visualizer: _uguiVisualizer);

            OperatorPool = new OperatorPool(
                logger: Logger,
                screenshotOptions: Config.ScreenshotOptions,
                visualizer: _uguiVisualizer,
                getScreenPoint: getScreenPoint,
                reachableStrategy: reachableStrategy,
                requireRegistration: false);
        }

        /// <inheritdoc/>
        public void Pause()
        {
            if (State != ReplayState.Replaying && State != ReplayState.Stepping)
            {
                throw new InvalidOperationException($"Can pause only when replaying or stepping, but was {State}.");
            }

            VerboseLogger?.Log(nameof(ReplayController), $"State transition: {State} to {ReplayState.Paused}");
            State = ReplayState.Paused;
        }

        /// <inheritdoc/>
        public void Resume()
        {
            if (State != ReplayState.Paused)
            {
                throw new InvalidOperationException($"Can resume only when paused, but was {State}.");
            }

            VerboseLogger?.Log(nameof(ReplayController), $"State transition: {State} to {ReplayState.Replaying}");
            State = ReplayState.Replaying;
        }

        /// <inheritdoc/>
        public void Step()
        {
            if (State != ReplayState.Paused)
            {
                throw new InvalidOperationException($"Can step only when paused, but was {State}.");
            }

            VerboseLogger?.Log(nameof(ReplayController), $"State transition: {State} to {ReplayState.Stepping}");
            State = ReplayState.Stepping;
        }

        /// <inheritdoc/>
        public void Stop()
        {
            if (State is not (ReplayState.Paused or ReplayState.PausedOnError))
            {
                throw new InvalidOperationException($"Can stop only when paused, but was {State}.");
            }

            VerboseLogger?.Log(nameof(ReplayController), $"State transition: {State} to {ReplayState.Stopped}");
            _cancelByStopButtonTokenSource?.Cancel();
        }

        /// <inheritdoc/>
        public void Skip()
        {
            if (State != ReplayState.PausedOnError)
            {
                throw new InvalidOperationException($"Can retry only when paused-on-error, but was {State}.");
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State} to {ReplayState.Replaying} (skipped)");
            State = ReplayState.Replaying;
        }

        /// <inheritdoc/>
        public void Retry()
        {
            if (State != ReplayState.PausedOnError)
            {
                throw new InvalidOperationException($"Can retry only when paused-on-error, but was {State}.");
            }

            VerboseLogger?.Log(nameof(ReplayController), $"State transition: {State} to {ReplayState.Retrying}");
            State = ReplayState.Retrying;
        }

        private void RetryCompleted()
        {
            if (State != ReplayState.Retrying)
            {
                throw new InvalidOperationException($"Can retry-completed only when retrying, but was {State}.");
            }

            VerboseLogger?.Log(nameof(ReplayController), $"State transition: {State} to {ReplayState.Replaying}");
            State = ReplayState.Replaying;
        }

        private void OnError(Exception e, IReplayableAction action)
        {
            if (State != ReplayState.Replaying && State != ReplayState.Stepping && State != ReplayState.Retrying)
            {
                throw new InvalidOperationException(
                    $"Can on-error only when replaying, stepping, or retrying, but was {State}.");
            }

            VerboseLogger?.Log(nameof(ReplayController), $"State transition: {State} to {ReplayState.PausedOnError}");
            State = ReplayState.PausedOnError;
            _actionSequenceWindow?.OnError(e, action);
        }

        /// <summary>
        /// Error occurred in parallel action.
        /// State transition to <c>Paused</c> (not <c>PausedOnError</c> because parallel action errors are not retryable and skippable) and display error detail.
        /// </summary>
        /// <param name="e">Exception occurred in parallel action</param>
        /// <param name="action">Errored parallel action</param>
        public void OnError(Exception e, IParallelReplayableAction action)
        {
            // Note: no transition state check for parallel action errors.

            var yaml = Config.SerializeToString<IReplayableAction>(action);
            Logger.LogWarning(nameof(ReplayController), $"Not completed parallel action: {e.Message}\n{yaml}");

            if (_actionSequenceWindow == null)
            {
                Logger.LogWarning(nameof(ReplayController),
                    "Parallel action failed and ActionSequenceWindow is not enabled. "
                    + "Stopping replay because retry/skip is not available without the window. "
                    + "Enable ShowActionSequenceWindow in ReplayConfig to handle errors interactively.");
                Logger.LogException(e);
                _cancelByStopButtonTokenSource?.Cancel();
                return;
            }

            if (Config.LogException)
            {
                Logger.LogException(e);
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State} to {ReplayState.Paused} (on parallel action error)");
            State = ReplayState.Paused; // Note: errored parallel actions are not retryable and skippable.
            _actionSequenceWindow?.OnError(e, action);
        }
    }
}
