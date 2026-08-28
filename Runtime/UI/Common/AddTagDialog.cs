// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Extensions;
using Ukai.Internals;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI.Common
{
    /// <summary>
    /// Modal for adding a tag: free text entry or picking from the shared candidate vocabulary,
    /// incrementally filtered. Reused by <c>MetadataDialog</c> and <c>DownloadDialog</c>.
    /// </summary>
    internal sealed class AddTagDialog : IDisposable
    {
        private readonly GameObject _dialogRoot;
        private readonly GameObject _candidateCellPrefab;
        private readonly InputField _tagNameInputField = null!;
        private readonly Button _cancelButton = null!;
        private readonly Button _addButton = null!;
        private readonly ScrollRect _candidateScroll;
        private readonly RectTransform _candidateContent;

        private readonly Config _config;
        private IReadOnlyCollection<string> _assignedTags = Array.Empty<string>();
        private IReadOnlyList<string> _candidates = Array.Empty<string>();
        private IReadOnlyList<string> _lastRenderedCandidates = Array.Empty<string>();

        public AddTagDialog(Config config)
        {
            _config = config;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/AddTagDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);
            _candidateCellPrefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/TagCandidateCell");

            foreach (var inputField in ComponentSearchBuffer<InputField>.GetComponentsInChildren(_dialogRoot))
            {
                switch (inputField.name)
                {
                    case "TagName":
                        _tagNameInputField = inputField;
                        break;
                    default:
                        Debug.LogError($"Unknown InputField: {inputField.name}");
                        break;
                }
            }

            foreach (var button in ComponentSearchBuffer<Button>.GetComponentsInChildren(_dialogRoot))
            {
                switch (button.name)
                {
                    case "CancelButton":
                        _cancelButton = button;
                        break;
                    case "AddButton":
                        _addButton = button;
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }

            _candidateScroll = _dialogRoot.GetComponentInChildrenByName<ScrollRect>("CandidateScroll");
            _candidateContent = _dialogRoot.GetComponentInChildrenByName<RectTransform>("CandidateContent");
        }

        /// <summary>
        /// Shows the dialog. <paramref name="assignedTags"/> drives both candidate exclusion and the
        /// <c>[Add]</c> interactable rule.
        /// </summary>
        public async UniTask<AddTagDialogResult> ShowDialogAsync(IReadOnlyCollection<string> assignedTags,
            CancellationToken cancellationToken = default)
        {
            _assignedTags = assignedTags;
            _tagNameInputField.SetTextWithoutNotify(string.Empty);

            var completionSource = new UniTaskCompletionSource<AddTagDialogResult>();

            _tagNameInputField.onValueChanged.RemoveAllListeners();
            _tagNameInputField.onValueChanged.AddListener(_ =>
            {
                RefreshCandidateList(completionSource);
                UpdateAddButtonInteractable();
            });

            _addButton.onClick.RemoveAllListeners();
            _addButton.onClick.AddListener(() =>
            {
                var tag = TagRules.NormalizeTag(_tagNameInputField.text);
                completionSource.TrySetResult(AddTagDialogResult.Added(tag));
            });

            _cancelButton.onClick.RemoveAllListeners();
            _cancelButton.onClick.AddListener(() =>
                completionSource.TrySetResult(AddTagDialogResult.Cancelled()));

            _dialogRoot.SetActive(true);
            using (cancellationToken.Register(() => completionSource.TrySetCanceled(cancellationToken)))
            {
                try
                {
                    SetActionButtonsInteractable(false);
                    // A failed fetch is already absorbed by TagCandidateCache (returns empty, logs
                    // internally), so no ErrorDialog here -- the shared vocabulary is a convenience,
                    // not something worth interrupting tag entry for.
                    _candidates = await _config.TagCandidates.GetAsync(_config.Backend, cancellationToken);
                    RefreshCandidateList(completionSource);
                    _cancelButton.interactable = true;
                    UpdateAddButtonInteractable();

                    return await completionSource.Task;
                }
                finally
                {
                    _dialogRoot.SetActive(false);
                }
            }
        }

        public void Dispose()
        {
            if (_dialogRoot == null) return;
            Object.Destroy(_dialogRoot);
        }

        private void SetActionButtonsInteractable(bool interactable)
        {
            _addButton.interactable = interactable;
            _cancelButton.interactable = interactable;
        }

        private static bool SameContents(IReadOnlyList<string> left, IReadOnlyList<string> right)
        {
            if (left.Count != right.Count)
            {
                return false;
            }

            for (var i = 0; i < left.Count; i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }

            return true;
        }

        private void RefreshCandidateList(UniTaskCompletionSource<AddTagDialogResult> completionSource)
        {
            var visible = TagRules.FilterCandidates(_candidates, _assignedTags, _tagNameInputField.text);
            // _assignedTags/_candidates are fixed for this dialog's lifetime, so visible is a pure
            // function of the filter text alone -- skip the destroy/rebuild when a keystroke didn't
            // actually change the matched set (e.g. typing past a still-unique match).
            if (SameContents(visible, _lastRenderedCandidates))
            {
                return;
            }

            _lastRenderedCandidates = visible;

            // Backward: SetParent(null) removes the child from _candidateContent immediately, so a
            // forward index walk would skip every other child.
            for (var i = _candidateContent.childCount - 1; i >= 0; i--)
            {
                var child = _candidateContent.GetChild(i);
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }

            foreach (var tag in visible)
            {
                var cellGo = Object.Instantiate(_candidateCellPrefab, _candidateContent, false);
                cellGo.name = $"Candidate:{tag}";
                cellGo.GetComponentInChildren<Text>().text = tag;

                // Single-click: sets the input via SetTextWithoutNotify -- onValueChanged does not fire,
                // so the list is not re-filtered and scroll position is preserved.
                cellGo.GetComponent<Button>().onClick.AddListener(() =>
                {
                    _tagNameInputField.SetTextWithoutNotify(tag);
                    UpdateAddButtonInteractable();
                });

                // Double-click: both this Button.onClick (above) and DoubleClickHandler fire on the
                // second click. The tag is captured directly here (not read back from the input field)
                // so confirmation does not depend on which of the two fires first.
                var doubleClickHandler = cellGo.AddComponent<DoubleClickHandler>();
                doubleClickHandler.DoubleClicked = () =>
                    completionSource.TrySetResult(AddTagDialogResult.Added(tag));
            }

            // VerticalLayoutGroup.preferredHeight is a value cached by CalculateLayoutInputVertical(),
            // which only runs during an actual layout rebuild pass -- reading LayoutUtility.GetPreferredHeight
            // without forcing one first would see a stale (usually zero) value.
            LayoutRebuilder.ForceRebuildLayoutImmediate(_candidateContent);
            var contentHeight = LayoutUtility.GetPreferredHeight(_candidateContent);
            _candidateContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, contentHeight);
            _candidateScroll.verticalNormalizedPosition = 1f;
        }

        private void UpdateAddButtonInteractable()
        {
            _addButton.interactable = TagRules.CanAdd(_tagNameInputField.text, _assignedTags);
        }

        /// <summary>
        /// Shows the dialog and, if a tag was added, appends it to <paramref name="tags"/> and re-renders
        /// <paramref name="tagFlow"/>. Shared by <c>MetadataDialog</c> and <c>DownloadDialog</c>'s
        /// "+" handlers, which are otherwise identical apart from which list they mutate.
        /// </summary>
        internal static async UniTaskVoid ShowAndApplyAsync(Config config, List<string> tags, TagFlow tagFlow,
            CancellationToken cancellationToken = default)
        {
            try
            {
                using var dialog = new AddTagDialog(config);
                var result = await dialog.ShowDialogAsync(tags, cancellationToken);
                if (result.IsAdded && TagRules.CanAdd(result.Tag, tags))
                {
                    tags.Add(result.Tag!);
                    tagFlow.Render(tags);
                }
            }
            catch (OperationCanceledException)
            {
                // silently exit on cancellation
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
