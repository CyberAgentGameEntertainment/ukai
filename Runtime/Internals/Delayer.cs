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
        private readonly bool _useTimeScale;
        private readonly IReplayStateController _replayStateController;
        private readonly ActionSequenceWindow? _actionSequenceWindow;

        // ReSharper disable once InconsistentNaming
        internal int _lastFrameCount; // Time.frameCount in captured action

        // ReSharper disable once InconsistentNaming
        internal float _lastTimestamp; // Time.unscaledTime in captured action

        public float LastTimestamp => _lastTimestamp;

        public Delayer(DelayMode delayMode, bool useTimeScale, IReplayStateController replayController,
            ActionSequenceWindow? actionSequenceWindow = null)
        {
            _delayMode = delayMode;
            _useTimeScale = useTimeScale;
            _replayStateController = replayController;
            _actionSequenceWindow = actionSequenceWindow;
            _lastFrameCount = 0;
            _lastTimestamp = 0f;
        }

        public async UniTask WaitForNextActionAsync(ReplayableAction nextAction,
            CancellationToken cancellationToken = default)
        {
            if (nextAction.DelayType == DelayType.NoDelay)
            {
                await UniTask.Yield();
            }
            else if (nextAction is ParallelReplayableAction parallelAction &&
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

        private async UniTask DelayByModeAsync(ReplayableAction nextAction, CancellationToken cancellationToken)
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

        private async UniTask DelayByFrameCountAsync(ReplayableAction nextAction, CancellationToken cancellationToken)
        {
            var frameDiff = nextAction.FrameCount - _lastFrameCount;
            if (nextAction is MultiFrameReplayableAction multiFrameAction)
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

        private async UniTask DelayByTimestampAsync(ReplayableAction nextAction, CancellationToken cancellationToken)
        {
            var timeDiff = nextAction.UnscaledTime - _lastTimestamp;
            if (nextAction is MultiFrameReplayableAction multiFrameAction)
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

                if (timeDiff > 1f)
                {
                    await UniTask.Delay(TimeSpan.FromSeconds(1D), ignoreTimeScale: !_useTimeScale,
                        cancellationToken: cancellationToken);
                }
                else
                {
                    await UniTask.Delay(TimeSpan.FromSeconds(timeDiff), ignoreTimeScale: !_useTimeScale,
                        cancellationToken: cancellationToken);
                }

                timeDiff -= 1f;
            }
            // Note: Negative values do not cause errors; not require strictness in YAML files.
        }

        private void UpdateProgressMessageToReplaying(ReplayableAction nextAction)
        {
            _actionSequenceWindow?.SetCountdownText(
                nextAction is ParallelReplayableAction { ActionPhase: ParallelActionPhase.End }
                    ? "Waiting..."
                    : "Replaying...");
        }
    }
}
