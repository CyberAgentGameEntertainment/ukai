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
        private readonly GameObject _candidateList;
        private readonly ScrollRect _candidateScroll;
        private readonly ToggleGroup _candidateToggleGroup;
        private readonly Button _addVerifyActionButton;
        private readonly GameObject _candidateCellPrefab;
        private readonly IReadOnlyList<IVerifyStrategy> _verifyStrategies;

        // The candidates the list shows, each with the strategy that returned it and its Toggle.
        private readonly List<(IVerifyStrategy Strategy, VerifyCandidate Candidate, Toggle Toggle)> _candidates = new();

        // Exists only in the object picking mode.
        private GameObject? _clickBlocker;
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
            _candidateCellPrefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/VerifyCandidateCell");
            _windowRoot = Object.Instantiate(prefab!, canvas.transform, false);
            _progressText = _windowRoot.GetComponentInChildrenByName<Text>("ProgressText");
            _stopButton = _windowRoot.GetComponentInChildrenByName<Button>("StopButton");
            _verifyButton = _windowRoot.GetComponentInChildrenByName<Button>("VerifyButton");
            _cancelButton = _windowRoot.GetComponentInChildrenByName<Button>("CancelButton", true);
            _candidateScroll = _windowRoot.GetComponentInChildrenByName<ScrollRect>("CandidateScroll", true);
            _candidateList = _candidateScroll.transform.parent.gameObject;
            _candidateToggleGroup = _candidateScroll.content.GetComponent<ToggleGroup>();
            _addVerifyActionButton =
                _windowRoot.GetComponentInChildrenByName<Button>("AddVerifyActionButton", true);

            _stopButton.onClick.AddListener(() => onStopClick.Invoke());
            _verifyButton.onClick.AddListener(EnterPickingMode);
            _cancelButton.onClick.AddListener(ExitPickingMode);
            _windowRoot.GetComponentInChildrenByName<Button>("CandidateListCancelButton", true).onClick
                .AddListener(() => SetCandidateListShown(false));
            _addVerifyActionButton.onClick.AddListener(AddVerifyAction);

            SetWindowPosition(_windowRoot);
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
        }

        private void ExitPickingMode()
        {
            if (_clickBlocker == null)
            {
                return;
            }

            SetCandidateListShown(false);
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
            if (_candidateList.activeSelf)
            {
                return;
            }

            foreach (var strategy in _verifyStrategies)
            {
                foreach (var candidate in strategy.FindCandidates(screenPosition))
                {
                    var cell = Object.Instantiate(_candidateCellPrefab, _candidateScroll.content, false);
                    cell.name = $"Candidate ({_candidates.Count.ToString()})";
                    cell.GetComponentInChildren<Text>().text = candidate.Label;
                    var toggle = cell.GetComponent<Toggle>();
                    toggle.group = _candidateToggleGroup;
                    toggle.onValueChanged.AddListener(_ =>
                        _addVerifyActionButton.interactable = _candidateToggleGroup.AnyTogglesOn());
                    _candidates.Add((strategy, candidate, toggle));
                }
            }

            SetCandidateListShown(_candidates.Count > 0);
        }

        // The window grows downward by the height of the list, and shrinks back.
        private void SetCandidateListShown(bool shown)
        {
            if (_candidateList.activeSelf == shown)
            {
                return;
            }

            _candidateList.SetActive(shown);
            _addVerifyActionButton.interactable = false;
            _candidateScroll.content.anchoredPosition = Vector2.zero;
            if (!shown)
            {
                foreach (var (_, _, toggle) in _candidates)
                {
                    Object.Destroy(toggle.gameObject);
                }

                _candidates.Clear();
            }

            // Moved by half of the height rather than changing the pivot to the top: the saved window position
            // is the anchored position of the center pivot.
            var height = ((RectTransform)_candidateList.transform).rect.height * (shown ? 1 : -1);
            var rectTransform = (RectTransform)_windowRoot.transform;
            rectTransform.sizeDelta += new Vector2(0, height);
            rectTransform.anchoredPosition -= new Vector2(0, height / 2);
        }

        private void AddVerifyAction()
        {
            var (strategy, candidate, _) = _candidates.Find(x => x.Toggle.isOn);

            // Returns to capture mode before capturing rather than after: the screenshot of the verify action is
            // taken at the end of the frame, and would show the candidate list.
            ExitPickingMode();
            strategy.CaptureAsync(candidate).AsUniTask().Forget();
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

        public void SetErrorMessage(string message)
        {
            ProgressMessage = $"<color=red>{message}</color>";
            _stopButton.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            if (_windowRoot == null)
            {
                return;
            }

            // Before saving the position: the window is moved while it shows the candidate list.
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
