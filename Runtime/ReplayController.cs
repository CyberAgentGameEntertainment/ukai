// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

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
        private static ReplayController? s_instance;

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
        public Config Config { get; private set; } = null!;

        /// <summary>
        /// <see cref="GameObjectFinder"/> that used in ReplayActions.
        /// </summary>
        public GameObjectFinder Finder { get; private set; } = null!;

        /// <summary>
        /// Pool of <c>IOperator</c> that used in ReplayActions.
        /// </summary>
        public OperatorPool OperatorPool { get; private set; } = null!;

        /// <summary>
        /// Visualizer used in <see cref="MovementReplayer"/>.
        /// </summary>
        public IMovementVisualizer? MovementVisualizer { get; private set; }

        /// <summary>
        /// Logger in replay operation set if you need.
        /// </summary>
        public ILogger Logger { get; private set; } = null!;

        /// <summary>
        /// Verbose logger in replay operation set if you need.
        /// </summary>
        public ILogger? VerboseLogger { get; private set; }

        /// <summary>
        /// Factor to multiply the captured drag and swipe speed by while fast replaying.
        /// It changes as the replay advances, so read it before the first <c>await</c> of an action.
        /// </summary>
        internal float DragSpeedFactor => _fastReplayController?.UnscaledSpeedFactor ?? 1f;

        /// <summary>
        /// Speed in pixels per second to pass to the drag operator for a drag or swipe captured over
        /// <paramref name="duration"/> seconds.
        /// </summary>
        // 0 selects the operator's default speed, which a speed under 1 px/s must not truncate to.
        internal static int GetDragSpeed(float distance, float duration, float speedFactor) =>
            duration > 0f ? Math.Max(1, (int)(distance / duration * speedFactor)) : 0;

        private FastReplayController? _fastReplayController;
        private ActionSequenceWindow? _actionSequenceWindow;
        private IVisualizer? _uguiVisualizer; // for dispose

        private CancellationTokenSource? _cancelByStopButtonTokenSource;
        private InitializeAction _initialCondition = new();
        private float _screenLongSideRatio = 1f;
        private float _screenShortSideRatio = 1f;

        // Reset by StartReplayAsync, then set by InitializeAction.ReplayActionAsync() from the first document in the YAML file.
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
                // A 0 side means no capture-time screen size is known (no InitializeAction), so keep 1:1
                // rather than dividing by zero.
                _screenLongSideRatio = capturedLongSide > 0 ? (float)currentLongSide / capturedLongSide : 1f;
                _screenShortSideRatio = capturedShortSide > 0 ? (float)currentShortSide / capturedShortSide : 1f;
            }
        }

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
        /// Drag end screen position that keeps the direction of the captured drag vector:
        /// the begin position scaled by <see cref="GetScaledScreenPosition"/>, plus the captured drag vector
        /// scaled by the short side ratio of the screen resolution at capture and playback.
        /// </summary>
        /// <param name="capturedBeginPosition">Drag begin screen position at capture.</param>
        /// <param name="capturedEndPosition">Drag end screen position at capture.</param>
        public Vector2 GetScaledScreenEndPositionWithFixedAspectRatio(Vector2 capturedBeginPosition,
            Vector2 capturedEndPosition)
        {
            // Scaling the drag vector per axis like the begin position would bend its direction when the aspect
            // ratio changes, and scaling the begin position by the short side ratio too would misplace the begin
            // of UI not anchored to the bottom left.
            return GetScaledScreenPosition(capturedBeginPosition) +
                   (capturedEndPosition - capturedBeginPosition) * _screenShortSideRatio;
        }

        /// <summary>
        /// Start replaying captured actions.
        /// </summary>
        /// <param name="config">Replay configurations.</param>
        /// <param name="cancellationToken">A token to observe while waiting for the task to complete.</param>
        /// <exception cref="InvalidOperationException"></exception>
        public async Awaitable StartReplayAsync(Config config, CancellationToken cancellationToken = default)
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

            _fastReplayController = config.FastReplay && config.UseTimeScale
                ? new FastReplayController(yamlReader.ActionCount * config.FastReplayPercent / 100,
                    config.FastReplayTimeScale)
                : null;

            _actionSequenceWindow?.Dispose();
            _actionSequenceWindow = config.ShowActionSequenceWindow
                ? new ActionSequenceWindow(yamlReader.ReadForwardQueue, config, this)
                : null;

            try
            {
                SetupTools(config);
                InitialCondition = new InitializeAction();

                VerboseLogger?.Log(nameof(ReplayController),
                    $"State transition: {State.ToString()} to {ReplayState.Replaying.ToString()}");
                State = ReplayState.Replaying;

                var delayer = new Delayer(config.DelayMode, this, config.UseTimeScale, _actionSequenceWindow);
                var parallelActionTasks = new Dictionary<uint, UniTask>();

                await RunReplayLoopAsync(yamlReader, delayer, parallelActionTasks, linkedTokenSource);

                VerboseLogger?.Log(nameof(ReplayController), $"Replay completed.");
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
                _fastReplayController?.RevertTimeScale();
                _fastReplayController = null;
                _actionSequenceWindow?.Dispose();
                _actionSequenceWindow = null;
                _cancelByStopButtonTokenSource?.Dispose();
                _cancelByStopButtonTokenSource = null;

                VerboseLogger?.Log(nameof(ReplayController),
                    $"State transition: {State.ToString()} to {ReplayState.Stopped.ToString()}");
                State = ReplayState.Stopped;
            }
        }

        private async UniTask ReplayActionAsync(ReplayableAction action, CancellationToken cancellationToken)
        {
            while (await TryReplayActionOnceAsync(action, cancellationToken)) { }
        }

        private async UniTask<bool> TryReplayActionOnceAsync(ReplayableAction action,
            CancellationToken cancellationToken)
        {
            try
            {
                await action.ReplayActionAsync(this, cancellationToken);
                if (State == ReplayState.Retrying) RetryCompleted();
                return false; // completed, no retry needed
            }
            catch (OperationCanceledException)
            {
                throw; // stop replaying
            }
            catch (Exception e)
            {
                if (!TryHandleActionError(e, action)) throw;
            }

            // wait for user action: skip or retry
            await UniTask.WaitWhile(() => State == ReplayState.PausedOnError, cancellationToken: cancellationToken);
            return State == ReplayState.Retrying; // true = retry, false = skip
        }

        private bool TryHandleActionError(Exception e, ReplayableAction action)
        {
            if (TryAutoSkip(e, action))
            {
                // Note: a stepped action usually errors in Paused because Delayer pauses before replaying it;
                // Stepping remains only when Step is pressed while the action is still running.
                // Ending the retry also keeps the skipped action from retrying forever.
                if (State == ReplayState.Stepping) Pause();
                else if (State == ReplayState.Retrying) RetryCompleted();
                return true; // TryReplayActionOnceAsync then returns false: no retry
            }

            var yaml = Config.SerializeToString(action);
            Logger.LogWarning(nameof(ReplayController), $"Not completed action: {e.Message}\n{yaml}");

            if (_actionSequenceWindow == null)
            {
                Logger.LogWarning(nameof(ReplayController),
                    "Rethrowing the exception because ActionSequenceWindow is not enabled. "
                    + "Enable ShowActionSequenceWindow in Config to retry or skip failed actions.");
                return false;
            }

            if (Config.LogException) Logger.LogException(e);
            OnError(e, action);
            return true;
        }

        private bool TryAutoSkip(Exception e, ReplayableAction action)
        {
            if (!action.AutoSkippable || e is not TimeoutException) return false;

            var kind = action is ParallelReplayableAction ? "parallel action" : "action";
            var yaml = Config.SerializeToString(action);
            Logger.LogWarning(nameof(ReplayController), $"Auto-skipped {kind}: {e.Message}\n{yaml}");
            _actionSequenceWindow?.OnAutoSkipped(action);
            return true;
        }

        private async UniTask ReplayParallelActionAsync(ParallelReplayableAction parallelAction,
            Dictionary<uint, UniTask> parallelActionTasks, CancellationTokenSource linkedTokenSource)
        {
            // A Start paired with a Cancel entry is an operation cancelled while capturing, so it is not replayed.
            if (parallelAction.PairedAction == null ||
                parallelAction.PairedAction.ActionPhase == ParallelActionPhase.Cancel)
            {
                return;
            }

            switch (parallelAction.ActionPhase)
            {
                case ParallelActionPhase.Start:
                    var task = parallelAction.ReplayActionAsync(this, linkedTokenSource.Token).AsUniTask();
                    parallelActionTasks[parallelAction.ActionId] = task;
                    break;

                case ParallelActionPhase.End:
                    await AwaitParallelActionEndAsync(parallelAction, parallelActionTasks);
                    break;
                case ParallelActionPhase.Cancel:
                    return;

                case ParallelActionPhase.NotInitialized:
                default:
                    throw new ArgumentOutOfRangeException(nameof(ParallelReplayableAction.ActionPhase),
                        parallelAction.ActionPhase, "Invalid value in ParallelActionPhase enum.");
            }
        }

        private async UniTask RunReplayLoopAsync(YamlReader yamlReader, Delayer delayer,
            Dictionary<uint, UniTask> parallelActionTasks,
            CancellationTokenSource linkedTokenSource)
        {
            while (true)
            {
                yamlReader.ReadForward();
                if (yamlReader.ReadForwardQueue.Count == 0) break;

                // Not NextActionAsync: awaiting the icon scroll would add its duration to the delay before every action,
                // and a forgotten wait per action piles up while actions come faster than the scroll.
                // Note: must be after `ReadForward()` and before `Dequeue()`
                _actionSequenceWindow?.NextAction();

                var action = yamlReader.ReadForwardQueue.Dequeue();
                LogNextAction(action);
                _fastReplayController?.NextAction();

                await delayer.WaitForNextActionAsync(action, linkedTokenSource.Token);

                if (action is ParallelReplayableAction parallelAction)
                    await ReplayParallelActionAsync(parallelAction, parallelActionTasks, linkedTokenSource);
                else
                    await ReplayActionAsync(action, linkedTokenSource.Token);
            }
        }

        private void LogNextAction(ReplayableAction action)
        {
            if (VerboseLogger == null) return;
            try
            {
                var yaml = Config.SerializeToString(action);
                VerboseLogger.Log(nameof(ReplayController), $"Next action:\n{yaml}");
            }
            catch (Exception e)
            {
                Logger.LogWarning(nameof(ReplayController),
                    $"Failed to serialize next action for logging: {e.Message}");
            }
        }

        private async UniTask AwaitParallelActionEndAsync(ParallelReplayableAction parallelAction,
            Dictionary<uint, UniTask> parallelActionTasks)
        {
            if (!parallelActionTasks.TryGetValue(parallelAction.ActionId, out var startedTask)) return;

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

        internal void SetupTools(Config config)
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
                timeoutSeconds: config.TimeoutSeconds,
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
                throw new InvalidOperationException(
                    $"Can pause only when replaying or stepping, but was {State.ToString()}.");
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State.ToString()} to {ReplayState.Paused.ToString()}");
            State = ReplayState.Paused;
        }

        /// <inheritdoc/>
        public void Resume()
        {
            if (State != ReplayState.Paused)
            {
                throw new InvalidOperationException($"Can resume only when paused, but was {State.ToString()}.");
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State.ToString()} to {ReplayState.Replaying.ToString()}");
            State = ReplayState.Replaying;
        }

        /// <inheritdoc/>
        public void Step()
        {
            if (State != ReplayState.Paused)
            {
                throw new InvalidOperationException($"Can step only when paused, but was {State.ToString()}.");
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State.ToString()} to {ReplayState.Stepping.ToString()}");
            State = ReplayState.Stepping;
        }

        /// <inheritdoc/>
        public void Stop()
        {
            if (State is not (ReplayState.Paused or ReplayState.PausedOnError))
            {
                throw new InvalidOperationException($"Can stop only when paused, but was {State.ToString()}.");
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State.ToString()} to {ReplayState.Stopped.ToString()}");
            _cancelByStopButtonTokenSource?.Cancel();
        }

        /// <inheritdoc/>
        public void Skip()
        {
            if (State != ReplayState.PausedOnError)
            {
                throw new InvalidOperationException(
                    $"Can retry only when paused-on-error, but was {State.ToString()}.");
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State.ToString()} to {ReplayState.Replaying.ToString()} (skipped)");
            State = ReplayState.Replaying;
        }

        /// <inheritdoc/>
        public void Retry()
        {
            if (State != ReplayState.PausedOnError)
            {
                throw new InvalidOperationException(
                    $"Can retry only when paused-on-error, but was {State.ToString()}.");
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State.ToString()} to {ReplayState.Retrying.ToString()}");
            State = ReplayState.Retrying;
        }

        private void RetryCompleted()
        {
            if (State != ReplayState.Retrying)
            {
                throw new InvalidOperationException(
                    $"Can retry-completed only when retrying, but was {State.ToString()}.");
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State.ToString()} to {ReplayState.Replaying.ToString()}");
            State = ReplayState.Replaying;
        }

        private void OnError(Exception e, ReplayableAction action)
        {
            // Note: accepts Paused rather than ending the step after the action in Delayer; Delayer consumes the
            //  step before the stepped action runs, and Pause can also be pressed while an action is running.
            if (State is not (ReplayState.Replaying or ReplayState.Paused or ReplayState.Stepping
                or ReplayState.Retrying))
            {
                throw new InvalidOperationException(
                    $"Can on-error only when replaying, paused, stepping, or retrying, but was {State.ToString()}.");
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State.ToString()} to {ReplayState.PausedOnError.ToString()}");
            State = ReplayState.PausedOnError;
            _actionSequenceWindow?.OnError(e, action);
        }

        /// <summary>
        /// Error occurred in parallel action.
        /// State transition to <c>Paused</c> (not <c>PausedOnError</c> because parallel action errors are not retryable and skippable) and display error detail.
        /// When <paramref name="action"/> is <see cref="ReplayableAction.AutoSkippable"/> and <paramref name="e"/> is a <see cref="TimeoutException"/>, the action is skipped with a warning and the replay continues instead, without changing <see cref="State"/>.
        /// When not replaying, only logs a warning without changing <see cref="State"/>, because a parallel action can report an error after the replay ends.
        /// </summary>
        /// <param name="e">Exception occurred in parallel action</param>
        /// <param name="action">Errored parallel action</param>
        public void OnError(Exception e, ParallelReplayableAction action)
        {
            if (!IsReplaying)
            {
                LogNotCompletedParallelAction(e, action);
                if (Config.LogException) Logger.LogException(e);
                return;
            }

            // Note: no per-state transition check while replaying; a parallel action runs in the background,
            //  so its error pauses the replay whatever the sequential action is doing.

            // Note: leaves State alone; a parallel action runs in the background, so State belongs to the
            //  sequential action, whose step or retry a parallel auto-skip must not end.
            if (TryAutoSkip(e, action)) return;

            LogNotCompletedParallelAction(e, action);

            if (_actionSequenceWindow == null)
            {
                Logger.LogWarning(nameof(ReplayController),
                    "Parallel action failed and ActionSequenceWindow is not enabled. "
                    + "Stopping replay because retry/skip is not available without the window. "
                    + "Enable ShowActionSequenceWindow in Config to handle errors interactively.");
                Logger.LogException(e);
                _cancelByStopButtonTokenSource?.Cancel();
                return;
            }

            if (Config.LogException)
            {
                Logger.LogException(e);
            }

            VerboseLogger?.Log(nameof(ReplayController),
                $"State transition: {State.ToString()} to {ReplayState.Paused.ToString()} (on parallel action error)");
            State = ReplayState.Paused; // Note: errored parallel actions are not retryable and skippable.
            _actionSequenceWindow?.OnError(e, action);
        }

        private void LogNotCompletedParallelAction(Exception e, ParallelReplayableAction action)
        {
            var yaml = Config.SerializeToString<ReplayableAction>(action);
            Logger.LogWarning(nameof(ReplayController), $"Not completed parallel action: {e.Message}\n{yaml}");
        }
    }
}
