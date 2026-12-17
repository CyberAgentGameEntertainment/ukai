// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Ukai.Extensions;
using Ukai.VerifyStrategies;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    internal sealed class CapturingWindow : IDisposable
    {
        private const string PlayerPrefsKeyPrefix = "ukai.ui.captureingwindow.";
        private const string PlayerPrefsKeyX = PlayerPrefsKeyPrefix + "x";
        private const string PlayerPrefsKeyY = PlayerPrefsKeyPrefix + "y";

        private readonly GameObject _windowRoot;
        private readonly Text _progressText;
        private readonly Button _stopButton;
        private readonly Button _verifyButton;
        private readonly Button _cancelButton;
        private readonly IReadOnlyList<IVerifyStrategy> _verifyStrategies;
        private readonly CanvasGroup _canvasGroup;

        // All windows on the screen, of every channel: the screen is shared by all channels.
        private static readonly List<CapturingWindow> s_windows = new();
        private static int s_hideRequests;

        // Exists only in the object picking mode.
        private GameObject? _clickBlocker;

        // The candidate list or the input dialog, while one of them is shown.
        private GameObject? _modal;
        private EventSystem? _eventSystemAtEntry;
        private bool _sendNavigationEventsAtEntry;

        public string ProgressMessage
        {
            get => _progressText.text;
            set => _progressText.text = value;
        }

        public CapturingWindow(Action onStopClick, int canvasSortingOrder,
            IReadOnlyList<IVerifyStrategy>? verifyStrategies = null)
        {
            _verifyStrategies = verifyStrategies ?? Array.Empty<IVerifyStrategy>();

            var canvas = UkaiCanvas.GetInstance(canvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/CapturingWindow");
            _windowRoot = Object.Instantiate(prefab!, canvas.transform, false);
            _progressText = _windowRoot.GetComponentInChildrenByName<Text>("ProgressText");
            _stopButton = _windowRoot.GetComponentInChildrenByName<Button>("StopButton");
            _verifyButton = _windowRoot.GetComponentInChildrenByName<Button>("VerifyButton");
            _cancelButton = _windowRoot.GetComponentInChildrenByName<Button>("CancelButton", true);
            // Added here rather than to the prefab: only this class sets its alpha.
            _canvasGroup = _windowRoot.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = s_hideRequests > 0 ? 0f : 1f;
            s_windows.Add(this);

            _stopButton.onClick.AddListener(() => onStopClick.Invoke());
            _verifyButton.onClick.AddListener(EnterPickingMode);
            _cancelButton.onClick.AddListener(ExitPickingMode);

            SetWindowPosition(_windowRoot);
            ShowCaptureModeMessage();
        }

        private void ShowCaptureModeMessage()
        {
            ProgressMessage = "<b>Capture mode:</b>\n";
        }

        private void EnterPickingMode()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                throw new InvalidOperationException("The object picking mode requires an EventSystem.");
            }

            _eventSystemAtEntry = eventSystem;
            _sendNavigationEventsAtEntry = eventSystem.sendNavigationEvents;
            eventSystem.sendNavigationEvents = false;

            // EventTrigger rather than a component of its own: the transparent Image only needs its clicks handed
            // over, and receiving the other pointer events too changes nothing, as it is at the very back.
            var clickBlocker = new GameObject("VerifyTargetPickingBlocker", typeof(RectTransform), typeof(Image),
                typeof(EventTrigger)) { layer = _windowRoot.layer };
            var rectTransform = (RectTransform)clickBlocker.transform;
            rectTransform.SetParent(_windowRoot.transform.parent, false);
            rectTransform.SetAsFirstSibling();
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.sizeDelta = Vector2.zero;
            clickBlocker.GetComponent<Image>().color = Color.clear;
            var pointerClick = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            pointerClick.callback.AddListener(eventData => OnScreenClicked(((PointerEventData)eventData).position));
            clickBlocker.GetComponent<EventTrigger>().triggers.Add(pointerClick);
            _clickBlocker = clickBlocker;

            SetPickingModeButtonsShown(true);
            ProgressMessage = "<b>Verify mode:</b>\nPick verify object";
        }

        private void ExitPickingMode()
        {
            if (_clickBlocker == null)
            {
                return;
            }

            CloseModal();
            ShowCaptureModeMessage();
            Object.Destroy(_clickBlocker);
            _clickBlocker = null;

            // To the EventSystem of the entry rather than EventSystem.current: the value belongs to it, and the
            // current one may be another by now.
            if (_eventSystemAtEntry != null)
            {
                _eventSystemAtEntry.sendNavigationEvents = _sendNavigationEventsAtEntry;
            }

            _eventSystemAtEntry = null;
            SetPickingModeButtonsShown(false);
        }

        private void SetPickingModeButtonsShown(bool shown)
        {
            _verifyButton.gameObject.SetActive(!shown);
            _stopButton.gameObject.SetActive(!shown);
            _cancelButton.gameObject.SetActive(shown);
        }

        private void OnScreenClicked(Vector2 screenPosition)
        {
            var candidates = new List<(IVerifyStrategy Strategy, VerifyCandidate Candidate)>();
            foreach (var strategy in _verifyStrategies)
            {
                foreach (var candidate in strategy.FindCandidates(screenPosition))
                {
                    candidates.Add((strategy, candidate));
                }
            }

            if (candidates.Count == 1)
            {
                ShowExpectedDialog(candidates[0].Strategy, candidates[0].Candidate);
            }
            else if (candidates.Count > 1)
            {
                ShowCandidateList(candidates, screenPosition);
            }
        }

        private void ShowCandidateList(List<(IVerifyStrategy Strategy, VerifyCandidate Candidate)> candidates,
            Vector2 screenPosition)
        {
            var list = ShowModal("VerifyCandidateList");
            list.GetComponentInChildrenByName<Button>("CandidateListOutside").onClick.AddListener(CloseModal);

            var panel = list.GetComponentInChildrenByName<RectTransform>("CandidateListPanel");
            var cellPrefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/VerifyCandidateCell");
            for (var i = 0; i < candidates.Count; i++)
            {
                var (strategy, candidate) = candidates[i];
                var cell = Object.Instantiate(cellPrefab, panel, false);
                cell.name = $"Candidate ({i.ToString()})";
                cell.GetComponentInChildren<Text>().text = $"\"{candidate.Value}\" in {candidate.Path}";
                cell.GetComponent<Button>().onClick.AddListener(() => ShowExpectedDialog(strategy, candidate));
            }

            // The pivot of the frame is put at the clicked position, and shifted back into the screen.
            // Rebuilt here rather than left to the next layout pass: the shift needs the size of the frame.
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            var canvas = (RectTransform)list.transform.parent;
            var canvasRect = canvas.rect;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screenPosition, null, out var position);
            position -= canvasRect.min; // The frame is anchored to the bottom left of the canvas.
            var min = Vector2.Scale(panel.rect.size, panel.pivot);
            var max = canvasRect.size - Vector2.Scale(panel.rect.size, Vector2.one - panel.pivot);
            panel.anchoredPosition = new Vector2(Mathf.Clamp(position.x, min.x, max.x),
                Mathf.Clamp(position.y, min.y, max.y));
        }

        private void ShowExpectedDialog(IVerifyStrategy strategy, VerifyCandidate candidate)
        {
            var dialog = ShowModal("VerifyExpectedDialog");
            dialog.GetComponentInChildrenByName<Text>("TargetPath").text = candidate.Path;
            var inputField = dialog.GetComponentInChildrenByName<InputField>("ExpectedInputField");
            inputField.text = candidate.Value;
            dialog.GetComponentInChildrenByName<Button>("ExpectedCancelButton").onClick.AddListener(CloseModal);
            dialog.GetComponentInChildrenByName<Button>("ExpectedOkButton").onClick.AddListener(() =>
            {
                var expected = inputField.text;

                // Returns to capture mode before capturing rather than after: the screenshot of the verify action
                // is taken at the end of the frame, and would show the dialog.
                ExitPickingMode();
                strategy.CaptureAsync(candidate, expected).AsUniTask().Forget();
            });
        }

        // The modal replaces the one shown, and is the last sibling: in front of the CapturingWindow, which it
        // blocks.
        private GameObject ShowModal(string prefabName)
        {
            CloseModal();
            var prefab = Resources.Load<GameObject>($"jp.co.cyberagent.ukai/Prefabs/{prefabName}");
            _modal = Object.Instantiate(prefab, _windowRoot.transform.parent, false);
            return _modal;
        }

        private void CloseModal()
        {
            if (_modal != null)
            {
                Object.Destroy(_modal);
            }

            _modal = null;
        }

        private static void SetWindowPosition(GameObject window)
        {
            var rectTransform = window.GetComponent<RectTransform>();
            var canvasRectTransform = window.transform.parent as RectTransform;
            var defaultX = 0;
            var defaultY = canvasRectTransform!.rect.height * 0.5f - rectTransform.rect.height * 0.75f;
            var x = PlayerPrefs.GetFloat(PlayerPrefsKeyX, defaultX);
            var y = PlayerPrefs.GetFloat(PlayerPrefsKeyY, defaultY);

            if (x < 0 || x >= canvasRectTransform.rect.width || y < 0 || y >= canvasRectTransform.rect.height)
            {
                x = defaultX;
                y = defaultY;
            }

            rectTransform.anchoredPosition = new Vector2(x, y);
        }

        public void Dispose()
        {
            // Removed before the null check: a window whose root is already destroyed must not stay in the list.
            s_windows.Remove(this);
            if (_windowRoot == null)
            {
                return;
            }

            ExitPickingMode();

            var rectTransform = _windowRoot.GetComponent<RectTransform>();
            PlayerPrefs.SetFloat(PlayerPrefsKeyX, rectTransform.anchoredPosition.x);
            PlayerPrefs.SetFloat(PlayerPrefsKeyY, rectTransform.anchoredPosition.y);
            // PlayerPrefs.Save (banned as RS0030) is allowed here: disposing on capture stop is an
            // explicit save point, not the player loop.
#pragma warning disable RS0030
            PlayerPrefs.Save();
#pragma warning restore RS0030

            Object.Destroy(_windowRoot);
        }

        /// <summary>
        /// Hides all <see cref="CapturingWindow"/>s on the screen until the end of the current frame.
        /// </summary>
        internal static void HideAllUntilEndOfFrame()
        {
            // Not awaited by the caller: the capture completes in the frame it is called, and the caller's
            // CancellationToken is not passed, since a cancel would leave the windows hidden.
            HideAllUntilEndOfFrameAsync().Forget();
        }

        private static async UniTaskVoid HideAllUntilEndOfFrameAsync()
        {
            // A counter rather than restoring on each end of frame: a request made after rendering waits for the
            // next end of frame, and the restore of an earlier request must not show the windows before then.
            if (++s_hideRequests == 1)
            {
                SetAllAlpha(0f);
            }

            try
            {
                // Started without an await before it, so it completes at the same end of frame as the screenshot
                // requested right after; the frame is rendered by then, whichever of the two resumes first.
                await Awaitable.EndOfFrameAsync();
            }
            finally
            {
                s_hideRequests--;
                if (s_hideRequests == 0)
                {
                    SetAllAlpha(1f);
                }
            }
        }

        // CanvasGroup.alpha rather than SetActive(false): deactivating interrupts the drag of WindowDragHandler and
        // the clicks on the buttons.
        private static void SetAllAlpha(float alpha)
        {
            // A window destroyed with its canvas, without Dispose, is dropped here; `== null` rather than `?.`, which
            // skips the destroyed-object check of UnityEngine.Object.
            s_windows.RemoveAll(window => window._canvasGroup == null);
            foreach (var window in s_windows)
            {
                window._canvasGroup.alpha = alpha;
            }
        }

        internal static void ClearPlayerPrefs()
        {
            PlayerPrefs.DeleteKey(PlayerPrefsKeyX);
            PlayerPrefs.DeleteKey(PlayerPrefsKeyY);
            // PlayerPrefs.Save (banned as RS0030) is allowed here: an explicit reset entry point,
            // not the player loop.
#pragma warning disable RS0030
            PlayerPrefs.Save();
#pragma warning restore RS0030
        }
    }
}
