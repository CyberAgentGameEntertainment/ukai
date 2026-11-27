// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Ukai.Extensions;
using Ukai.Internals;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    /// <summary>
    /// Displays a sequence of actions.
    /// </summary>
    internal sealed class ActionSequenceWindow : IDisposable
    {
        private readonly Queue<ReplayableAction> _forwardQueue;
        private readonly int _queueSize; // displayed count is 2x (forward and backward queue size) -1

        private readonly IReplayStateController _replayStateController;
        private readonly ActionIconPool _iconPool;

        private readonly GameObject _windowRoot;
        private readonly RectTransform _nextActionBackgroundRect;
        private readonly Text _countdownText;
        private readonly RectTransform _countdownTextRect;
        private readonly GameObject _pauseMenu;
        private readonly Queue<ActionIcon> _displayedIconQueue = new();
        private readonly Button _resumeButton;
        private readonly Button _stepButton;
        private readonly Button _retryButton;
        private readonly Button _skipButton;

        private const int IconIndent = 32; // horizontal offset per parallel-action lane
        private const int IconSpacing = 72;
        private const float IconScrollDurationSeconds = 0.2f;
        private const float IconScrollUnitsPerSecond = IconSpacing / IconScrollDurationSeconds;

        private readonly List<ParallelReplayableAction?> _parallelActionsLane = new() { null }; // 0 is non-parallel
        private readonly Queue<int> _laneQueue = new(); // icons display lane, use for countdown text position

        private readonly ActionDetailWindow _detailWindow;

        private float _remainingScrollY;
        private bool _scrolling;
        private bool _disposed;

        // Not the WaitWhile overload that takes a state: UniTask adds it in 2.5.7, newer than the 2.5.1 this package supports.
        private readonly Func<bool> _isScrollingAndNotDisposed;

        /// <inheritdoc/>
        public void Dispose()
        {
            _disposed = true;
            while (_displayedIconQueue.Count > 0)
            {
                ReturnIcon(_displayedIconQueue.Dequeue());
            }

            _detailWindow.Dispose();

            if (_windowRoot != null)
            {
                Object.Destroy(_windowRoot);
            }
        }

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="forwardQueue"></param>
        /// <param name="config"></param>
        /// <param name="controller"></param>
        public ActionSequenceWindow(Queue<ReplayableAction> forwardQueue, Config config,
            IReplayStateController controller)
        {
            _forwardQueue = forwardQueue; // empty at the beginning
            _queueSize = config.ReadForwardQueueSize;
            _replayStateController = controller;
            _isScrollingAndNotDisposed = () => _scrolling && !_disposed;
            _iconPool = new ActionIconPool(config);

            var canvas = UkaiCanvas.GetInstance(config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ActionSequenceWindow");
            _windowRoot = Object.Instantiate(prefab!, canvas.transform, false);

            var background = _windowRoot.GetComponentInChildren<Image>();
            if (background.gameObject.TryGetComponent<ActionIcon>(out var clickHandler))
            {
                clickHandler.OnClick += OnIconClicked;
            }

            var nextActionBackground = _windowRoot.GetComponentInChildrenByName<Image>("NextActionBackground");
            _nextActionBackgroundRect = nextActionBackground.GetComponent<RectTransform>();

            _countdownText = _windowRoot.GetComponentInChildrenByName<Text>("CountdownText");
            _countdownTextRect = _countdownText.GetComponent<RectTransform>();

            _pauseMenu = _windowRoot.GetComponentInChildrenByName<Image>("PauseMenu").gameObject;
            _pauseMenu.SetActive(false);

            var stopButton = _windowRoot.GetComponentInChildrenByName<Button>("StopButton", true);
            stopButton.onClick.AddListener(Stop);

            _resumeButton = _windowRoot.GetComponentInChildrenByName<Button>("ResumeButton", true);
            _resumeButton.onClick.AddListener(Resume);

            _stepButton = _windowRoot.GetComponentInChildrenByName<Button>("StepButton", true);
            _stepButton.onClick.AddListener(Step);

            _retryButton = _windowRoot.GetComponentInChildrenByName<Button>("RetryButton", true);
            _retryButton.onClick.AddListener(Retry);

            _skipButton = _windowRoot.GetComponentInChildrenByName<Button>("SkipButton", true);
            _skipButton.onClick.AddListener(Skip);

            _detailWindow = new ActionDetailWindow(config);
            _detailWindow.Hide();
        }

        /// <summary>
        /// Scroll icons and show the next action, and wait for the icons to finish scrolling.
        /// </summary>
        /// <returns>Completes when the icons finish scrolling, including the scrolls of the earlier calls.</returns>
        public UniTask NextActionAsync()
        {
            NextAction();
            return _scrolling
                ? UniTask.WaitWhile(_isScrollingAndNotDisposed)
                : UniTask.CompletedTask;
        }

        /// <summary>
        /// Start scrolling icons and show the next action, without waiting for the scroll.
        /// </summary>
        public void NextAction()
        {
            if (_displayedIconQueue.Count == 0)
            {
                InitializeQueuedIcons();
            }
            else
            {
                ScrollIcons();
            }

            var iconX = _laneQueue.Dequeue() * -IconIndent;
            _nextActionBackgroundRect.anchoredPosition = new Vector2(iconX, 0);
            _countdownTextRect.anchoredPosition = new Vector2(iconX + 16, 20);
            _countdownTextRect.SetAsLastSibling();
        }

        private void InitializeQueuedIcons()
        {
            var actions = _forwardQueue.ToArray();
            for (var i = 0; i < Math.Min(actions.Length, _queueSize); i++)
            {
                RentIconForAction(actions[i], i * -IconSpacing);
            }
        }

        private void ScrollIcons()
        {
            // Snap the unfinished scroll rather than queue this one after it: queued scrolls fall further behind
            // the next action highlight while actions come faster than the scroll.
            FinishScroll();

            // Add new icon if there are more actions in the queue
            if (_forwardQueue.Count >= _queueSize)
            {
                var newAction = _forwardQueue.ToArray()[_queueSize - 1];
                RentIconForAction(newAction, _queueSize * -IconSpacing);
            }

            _remainingScrollY = IconSpacing;
            if (!_scrolling)
            {
                AnimateScrollAsync().Forget();
            }
        }

        // One loop shared by all calls, rather than one loop per call moving a snapshot of the icons:
        // a snapshot keeps moving an icon after it is returned and rented again.
        private async UniTask AnimateScrollAsync()
        {
            _scrolling = true;
            while (_remainingScrollY > 0f)
            {
                var delta = MathF.Min(IconScrollUnitsPerSecond * Time.deltaTime, _remainingScrollY);
                _remainingScrollY -= delta;
                MoveIcons(delta);

                await UniTask.NextFrame();
                if (_disposed)
                {
                    return;
                }
            }

            FinishScroll();
            _scrolling = false;
        }

        private void FinishScroll()
        {
            MoveIcons(_remainingScrollY);
            _remainingScrollY = 0f;

            // Return icons that have moved out of view
            while (_displayedIconQueue.Count >= _queueSize * 2)
            {
                ReturnIcon(_displayedIconQueue.Dequeue());
            }
        }

        private void MoveIcons(float deltaY)
        {
            foreach (var icon in _displayedIconQueue)
            {
                ((RectTransform)icon.transform).anchoredPosition += new Vector2(0f, deltaY);
            }
        }

        private void RentIconForAction(ReplayableAction action, float y)
        {
            var lane = 0;
            if (action is ParallelReplayableAction parallelAction)
            {
                lane = parallelAction.ActionPhase == ParallelActionPhase.Start
                    ? AssignParallelActionLane(parallelAction)
                    : FindAndReleaseParallelActionLane(parallelAction);
                // Note: cases where lane == 0: End or Cancel without Start
            }

            var key1 = action.GetType().Name;
            var key2 = action.IconText;
            var actionIcon = _iconPool.Rent(key1, key2);
            actionIcon.Action = action;
            actionIcon.OnClick += OnIconClicked;

            var iconTransform = actionIcon.gameObject.GetComponent<RectTransform>();
            iconTransform.SetParent(_windowRoot.transform, false);
            iconTransform.anchoredPosition = new Vector2(lane * -IconIndent, y);

            _displayedIconQueue.Enqueue(actionIcon);
            _laneQueue.Enqueue(lane);

            actionIcon.gameObject.SetActive(true);
        }

        private void ReturnIcon(ActionIcon actionIcon)
        {
            actionIcon.OnClick -= OnIconClicked;
            _iconPool.Return(actionIcon);
        }

        private void OnIconClicked(ReplayableAction? action)
        {
            if (_replayStateController.State == ReplayState.Replaying)
            {
                _replayStateController.Pause();
                ShowPauseMenu();
            }

            if (action == null) // click background
            {
                DismissDetailWindow();
                return;
            }

            ShowDetailWindow(action);
        }

        /// <summary>
        /// Paused on error.
        /// </summary>
        /// <param name="e">Exception to display</param>
        /// <param name="action">Action that caused the error</param>
        public void OnError(Exception e, ReplayableAction action)
        {
            if (_replayStateController.State == ReplayState.PausedOnError)
            {
                ShowPauseMenu(true);
            }
            else if (_replayStateController.State == ReplayState.Paused && action is ParallelReplayableAction)
            {
                ShowPauseMenu(); // Note: errored parallel actions are not retryable and skippable.
            }
            else
            {
                throw new InvalidOperationException("Only paused-on-error or paused with parallel action.");
            }

            ShowDetailWindow(action, e);
        }

        /// <summary>
        /// Shows the auto-skipped error icon on the icon of an action that the replay skipped automatically.
        /// </summary>
        /// <param name="action">Skipped action</param>
        public void OnAutoSkipped(ReplayableAction action)
        {
            foreach (var actionIcon in _displayedIconQueue)
            {
                // Match by instance, not by ActionId: the paired Start/End/Cancel actions share the ActionId.
                if (actionIcon.Action == action)
                {
                    actionIcon.OnAutoSkipped = true;
                }
            }
        }

        private void ShowDetailWindow(ReplayableAction action, Exception? e = null)
        {
            foreach (var actionIcon in _displayedIconQueue)
            {
                if (actionIcon.Action == action)
                {
                    actionIcon.OnHighlight = true;
                    if (e != null)
                    {
                        actionIcon.OnError = true; // do not clear on-error badge.
                    }
                }
                else
                {
                    actionIcon.OnHighlight = false;
                }
            }

            _detailWindow.DisplayActionDetail(action, e);
        }

        private void DismissDetailWindow()
        {
            foreach (var actionIcon in _displayedIconQueue)
            {
                actionIcon.OnHighlight = false;
                // Note: not dismissing on-error indicator
            }

            _detailWindow.Hide();
        }

        private void ShowPauseMenu(bool onError = false)
        {
            _resumeButton.gameObject.SetActive(!onError);
            _stepButton.gameObject.SetActive(!onError);
            _retryButton.gameObject.SetActive(onError);
            _skipButton.gameObject.SetActive(onError);
            _pauseMenu.SetActive(true);
        }

        private int AssignParallelActionLane(ParallelReplayableAction action)
        {
            for (var i = 1; i < _parallelActionsLane.Count; i++)
            {
                if (_parallelActionsLane[i] != null)
                {
                    continue;
                }

                _parallelActionsLane[i] = action;
                return i;
            }

            _parallelActionsLane.Add(action);
            return _parallelActionsLane.Count - 1;
        }

        private int FindAndReleaseParallelActionLane(ParallelReplayableAction action)
        {
            for (var i = 1; i < _parallelActionsLane.Count; i++)
            {
                if (_parallelActionsLane[i] == null || _parallelActionsLane[i]!.ActionId != action.ActionId)
                {
                    continue;
                }

                _parallelActionsLane[i] = null;
                return i;
            }

            return 0; // Note: cases where lane == 0: End or Cancel without Start
        }

        /// <summary>
        /// Display a message near the next action icon.
        /// </summary>
        /// <param name="message"></param>
        public void SetCountdownText(string message)
        {
            if (_countdownText == null)
            {
                return;
            }

            _countdownText.text = message;
        }

        private void Stop()
        {
            _replayStateController.Stop();
        }

        private void Resume()
        {
            DismissDetailWindow();
            _pauseMenu.SetActive(false);
            _replayStateController.Resume();
        }

        private void Step()
        {
            DismissDetailWindow();
            // Note: keep pause menu visible
            _replayStateController.Step();
        }

        private void Retry()
        {
            SetCountdownText("Retrying...");
            DismissDetailWindow();
            _pauseMenu.SetActive(false);
            _replayStateController.Retry();
        }

        private void Skip()
        {
            DismissDetailWindow();
            _pauseMenu.SetActive(false);
            _replayStateController.Skip();
        }
    }
}
