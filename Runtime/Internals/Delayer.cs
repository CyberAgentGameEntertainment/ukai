// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using Ukai.UI;
using DelayType = Ukai.ReplayableActions.DelayType;

namespace Ukai.Internals
{
    internal class Delayer
    {
        private readonly DelayMode _delayMode;
        private readonly IReplayStateController _replayStateController;
        private readonly ActionSequenceWindow? _actionSequenceWindow;

        // ReSharper disable once InconsistentNaming
        internal int _lastFrameCount; // Time.frameCount in captured action

        // ReSharper disable once InconsistentNaming
        internal float _lastTimestamp; // Time.unscaledTime in captured action

        public float LastTimestamp => _lastTimestamp;

        public Delayer(DelayMode delayMode, IReplayStateController replayController,
            ActionSequenceWindow? actionSequenceWindow = null)
        {
            _delayMode = delayMode;
            _replayStateController = replayController;
            _actionSequenceWindow = actionSequenceWindow;
            _lastFrameCount = 0;
            _lastTimestamp = 0f;
        }

        public async UniTask WaitForNextActionAsync(IReplayableAction nextAction,
            CancellationToken cancellationToken = default)
        {
            if (nextAction.DelayType == DelayType.NoDelay)
            {
                await UniTask.Yield();
            }
            else if (nextAction is IParallelReplayableAction parallelAction &&
                     parallelAction.ActionPhase != ParallelActionPhase.Start)
            {
                await UniTask.Yield(); // only delay the Start phase of parallel actions
            }
            else
            {
                await DelayByModeAsync(nextAction, cancellationToken);
            }

            while (_replayStateController.State == ReplayState.Paused)
            {
                await UniTask.NextFrame(cancellationToken);
            }

            UpdateProgressMessageToReplaying(nextAction);
            _lastFrameCount = nextAction.FrameCount;
            _lastTimestamp = nextAction.UnscaledTime;

            if (_replayStateController.State == ReplayState.Stepping)
            {
                _replayStateController.Pause();
            }
        }

        private async UniTask DelayByModeAsync(IReplayableAction nextAction, CancellationToken cancellationToken)
        {
            switch (_delayMode)
            {
                case DelayMode.DelayByFrameCount:
                    await DelayByFrameCountAsync(nextAction, cancellationToken);
                    break;
                case DelayMode.DelayByTimestamp:
                    await DelayByTimestampAsync(nextAction, cancellationToken);
                    break;
                case DelayMode.NoDelay:
                    await UniTask.Yield();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(_delayMode), _delayMode, null);
            }
        }

        private async UniTask DelayByFrameCountAsync(IReplayableAction nextAction, CancellationToken cancellationToken)
        {
            var frameDiff = nextAction.FrameCount - _lastFrameCount;
            if (nextAction is IMultiFrameReplayableAction multiFrameAction)
            {
                frameDiff -= multiFrameAction.DurationFrames;
            }

            while (frameDiff > 0)
            {
                _actionSequenceWindow?.SetCountdownText($"{frameDiff:#,0}f");

                while (_replayStateController.State == ReplayState.Paused)
                {
                    await UniTask.NextFrame(cancellationToken);
                }

                if (_replayStateController.State == ReplayState.Stepping)
                {
                    break;
                }

                await UniTask.NextFrame(cancellationToken);
                frameDiff--;
            }
            // Note: Negative values do not cause errors; not require strictness in YAML files.
        }

        private async UniTask DelayByTimestampAsync(IReplayableAction nextAction, CancellationToken cancellationToken)
        {
            var timeDiff = nextAction.UnscaledTime - _lastTimestamp;
            if (nextAction is IMultiFrameReplayableAction multiFrameAction)
            {
                timeDiff -= multiFrameAction.Duration;
            }

            while (timeDiff > 0)
            {
                _actionSequenceWindow?.SetCountdownText($"{timeDiff:#,0}s");

                while (_replayStateController.State == ReplayState.Paused)
                {
                    await UniTask.NextFrame(cancellationToken);
                }

                if (_replayStateController.State == ReplayState.Stepping)
                {
                    break;
                }

                // THP4001 (do not use scaled time) does not fit: ignoreTimeScale: false is deliberate
                // so that fast replay, which raises Time.timeScale, also shortens these waits; pause is
                // handled by the Paused polling loop above, not by the delay itself.
#pragma warning disable THP4001
                if (timeDiff > 1f)
                {
                    await UniTask.Delay(TimeSpan.FromSeconds(1D), ignoreTimeScale: false,
                        cancellationToken: cancellationToken);
                }
                else
                {
                    await UniTask.Delay(TimeSpan.FromSeconds(timeDiff), ignoreTimeScale: false,
                        cancellationToken: cancellationToken);
                }
#pragma warning restore THP4001

                timeDiff -= 1f;
            }
            // Note: Negative values do not cause errors; not require strictness in YAML files.
        }

        private void UpdateProgressMessageToReplaying(IReplayableAction nextAction)
        {
            _actionSequenceWindow?.SetCountdownText(
                nextAction is IParallelReplayableAction { ActionPhase: ParallelActionPhase.End }
                    ? "Waiting..."
                    : "Replaying...");
        }
    }
}
