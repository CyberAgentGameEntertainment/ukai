// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using Ukai.Internals;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    [FocusGameView]
    public sealed class AddTagDialogTest : IDisposable
    {
        private static readonly GameObjectFinder s_finder = new(0.5D);
        private static readonly GameObjectFinder s_shortFinder = new(0.2D);

        private Config _config;
        private AddTagDialog? _sut;

        public void Dispose()
        {
            _sut?.Dispose();
            _sut = null;
        }

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            _config = new Config
                { TagCandidates = new TagCandidateCache() }; // isolate from the process-wide Shared instance
        }

        [TearDown]
        public void TearDown()
        {
            _sut?.Dispose();
            _sut = null;
            UkaiCanvas.DisposeInstance();
        }

        private static async UniTask Click(string name)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null, $"Button '{name}' not found");

            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);
        }

        private static async UniTask TextInput(string name, string value)
        {
            var matcher = new ComponentMatcher(componentType: typeof(InputField), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher);
            Assume.That(finderResult.GameObject, Is.Not.Null, $"InputField '{name}' not found");

            var inputOperator = new UguiTextInputOperator();
            await inputOperator.OperateAsync(finderResult.GameObject, value, CancellationToken.None);
        }

        private static async UniTask<GameObject> FindCandidateAsync(string tag, bool interactable = true)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: $"Candidate:{tag}");
            var finderResult = interactable
                ? await s_finder.FindByMatcherAsync(matcher, interactable: true)
                : await s_finder.FindByMatcherAsync(matcher, reachable: false);
            return finderResult.GameObject;
        }

        private static async UniTask<List<string>> GetDisplayedCandidateLabelsAsync()
        {
            var contentResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(RectTransform), "CandidateContent"), reachable: false);
            var content = contentResult.GameObject.GetComponent<RectTransform>();

            var labels = new List<string>();
            for (var i = 0; i < content.childCount; i++)
            {
                var text = content.GetChild(i).GetComponentInChildren<Text>();
                if (text != null) labels.Add(text.text);
            }

            return labels;
        }

        private static void SimulateDoubleClick(GameObject target)
        {
            var pointerEventData = new PointerEventData(EventSystem.current) { clickCount = 2 };
            ExecuteEvents.Execute(target, pointerEventData, ExecuteEvents.pointerClickHandler);
        }

        // --- Candidate list: sourcing ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendNotSet_TheCandidateListIsEmpty()
        {
            _config.Backend = null;
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            var labels = await GetDisplayedCandidateLabelsAsync();
            Assert.That(labels, Is.Empty);

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_CandidatesAreListedInAscendingOrdinalOrder()
        {
            _config.Backend = new SpyBackend { TagCandidatesResult = new[] { "banana", "Apple", "cherry" } };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            var labels = await GetDisplayedCandidateLabelsAsync();

            Assert.That(labels, Is.Ordered.Using<string>(StringComparer.Ordinal));
            Assert.That(labels, Is.EquivalentTo(new[] { "banana", "Apple", "cherry" }));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_AlreadyAssignedTagsAreNotListed()
        {
            _config.Backend = new SpyBackend { TagCandidatesResult = new[] { "regression", "ios" } };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(new[] { "regression" }).Forget();
            await Awaitable.NextFrameAsync();

            var labels = await GetDisplayedCandidateLabelsAsync();

            Assert.That(labels, Does.Not.Contain("regression"));
            Assert.That(labels, Does.Contain("ios"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CandidateFetchInProgress_TheActionButtonsAreNotInteractable()
        {
            _config.Backend = new SpyBackend { FetchTagCandidatesGate = new UniTaskCompletionSource() };
            var spyBackend = (SpyBackend)_config.Backend;
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            var addResult = await s_shortFinder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddButton"), reachable: false);
            Assert.That(addResult.GameObject.GetComponent<Button>().interactable, Is.False,
                "AddButton should be non-interactable while the candidate fetch is in progress");
            var cancelResult = await s_shortFinder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CancelButton"), reachable: false);
            Assert.That(cancelResult.GameObject.GetComponent<Button>().interactable, Is.False,
                "CancelButton should be non-interactable while the candidate fetch is in progress");

            // teardown
            spyBackend.FetchTagCandidatesGate!.TrySetResult();
            await Awaitable.NextFrameAsync();
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CandidateFetchFails_TheCandidateListIsEmpty()
        {
            _config.Backend = new SpyBackend
                { FetchTagCandidatesAsyncException = new BackendException("fetch failed") };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: fetch failed"));

            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            var labels = await GetDisplayedCandidateLabelsAsync();
            Assert.That(labels, Is.Empty);

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CandidateFetchFails_NoErrorDialogIsShown()
        {
            _config.Backend = new SpyBackend
                { FetchTagCandidatesAsyncException = new BackendException("fetch failed") };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: fetch failed"));

            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            Exception? caughtEx = null;
            try
            {
                await s_shortFinder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "no ErrorDialog should appear for a failed candidate fetch");

            // teardown
            await Click("CancelButton");
        }

        // --- Filtering ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TypeFilterText_OnlyCaseInsensitiveSubstringMatchesAreListed()
        {
            _config.Backend = new SpyBackend { TagCandidatesResult = new[] { "REGRESSION", "ios", "crash-on-boot" } };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("TagName", "regr");
            await Awaitable.NextFrameAsync();

            var labels = await GetDisplayedCandidateLabelsAsync();
            Assert.That(labels, Is.EquivalentTo(new[] { "REGRESSION" }));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TypeFilterText_TheListedCandidatesRemainInAscendingOrdinalOrder()
        {
            _config.Backend = new SpyBackend { TagCandidatesResult = new[] { "tag-banana", "tag-Apple" } };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("TagName", "tag-");
            await Awaitable.NextFrameAsync();

            var labels = await GetDisplayedCandidateLabelsAsync();
            Assert.That(labels, Is.Ordered.Using<string>(StringComparer.Ordinal));

            // teardown
            await Click("CancelButton");
        }

        // --- Single click ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SingleClickCandidate_TheTextInputShowsThatCandidate()
        {
            _config.Backend = new SpyBackend { TagCandidatesResult = new[] { "regression" } };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            var candidate = await FindCandidateAsync("regression");
            await new UguiClickOperator().OperateAsync(candidate);
            await Awaitable.NextFrameAsync();

            var inputResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField), "TagName"));
            Assert.That(inputResult.GameObject.GetComponent<InputField>().text, Is.EqualTo("regression"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SingleClickCandidate_TheCandidateListIsUnchanged()
        {
            _config.Backend = new SpyBackend { TagCandidatesResult = new[] { "regression", "ios" } };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            var labelsBeforeClick = await GetDisplayedCandidateLabelsAsync();
            var candidate = await FindCandidateAsync("regression");
            await new UguiClickOperator().OperateAsync(candidate);
            await Awaitable.NextFrameAsync();
            var labelsAfterClick = await GetDisplayedCandidateLabelsAsync();

            Assert.That(labelsAfterClick, Is.EqualTo(labelsBeforeClick));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SingleClickCandidateInAScrolledList_TheScrollPositionIsPreserved()
        {
            _config.Backend = new SpyBackend
            {
                TagCandidatesResult = Enumerable.Range(0, 30).Select(i => $"tag-{i:00}").ToList(),
            };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), "CandidateScroll"), reachable: false);
            var scrollRect = scrollResult.GameObject.GetComponent<ScrollRect>();
            scrollRect.verticalNormalizedPosition = 0.3f;
            var scrollPositionBeforeClick = scrollRect.verticalNormalizedPosition;

            var candidate = await FindCandidateAsync("tag-15", interactable: false);
            await new UguiClickOperator().OperateAsync(candidate);
            await Awaitable.NextFrameAsync();

            Assert.That(scrollRect.verticalNormalizedPosition, Is.EqualTo(scrollPositionBeforeClick).Within(0.001f));

            // teardown
            await Click("CancelButton");
        }

        // --- Double click ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DoubleClickCandidate_TheDialogClosesReportingThatTagAsAdded()
        {
            _config.Backend = new SpyBackend { TagCandidatesResult = new[] { "regression" } };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            var resultTask = _sut.ShowDialogAsync(Array.Empty<string>());
            await Awaitable.NextFrameAsync();

            var candidate = await FindCandidateAsync("regression");
            SimulateDoubleClick(candidate);
            var result = await resultTask;

            Assert.That(result.IsAdded, Is.True);
            Assert.That(result.Tag, Is.EqualTo("regression"));
        }

        // --- Add button interactable rule ---

        [TestCase("")]
        [TestCase("   ")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EmptyOrWhitespaceInput_TheAddButtonIsNotInteractable(string text)
        {
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("TagName", text);
            await Awaitable.NextFrameAsync();

            var addResult = await s_shortFinder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddButton"), reachable: false);
            Assert.That(addResult.GameObject.GetComponent<Button>().interactable, Is.False);

            // teardown
            await Click("CancelButton");
        }

        [TestCase("assigned")]
        [TestCase(" assigned ")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InputExactlyMatchesAnAssignedTag_TheAddButtonIsNotInteractable(string text)
        {
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(new[] { "assigned" }).Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("TagName", text);
            await Awaitable.NextFrameAsync();

            var addResult = await s_shortFinder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddButton"), reachable: false);
            Assert.That(addResult.GameObject.GetComponent<Button>().interactable, Is.False);

            // teardown
            await Click("CancelButton");
        }

        [TestCase("new-tag")]
        [TestCase("ASSIGNED")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task InputDoesNotExactlyMatchAnyAssignedTag_TheAddButtonIsInteractable(string text)
        {
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(new[] { "assigned" }).Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("TagName", text);
            await Awaitable.NextFrameAsync();

            var addResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddButton"), interactable: true);
            Assert.That(addResult.GameObject, Is.Not.Null);

            // teardown
            await Click("CancelButton");
        }

        // --- Confirming / cancelling ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickAddWithFreeTextInput_TheDialogClosesReportingTheTrimmedValueAsAdded()
        {
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            var resultTask = _sut.ShowDialogAsync(Array.Empty<string>());
            await Awaitable.NextFrameAsync();

            await TextInput("TagName", " crash-on-boot ");
            await Click("AddButton");
            var result = await resultTask;

            Assert.That(result.IsAdded, Is.True);
            Assert.That(result.Tag, Is.EqualTo("crash-on-boot"));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickAddAfterSelectingACandidate_TheDialogClosesReportingThatCandidateAsAdded()
        {
            _config.Backend = new SpyBackend { TagCandidatesResult = new[] { "regression" } };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            var resultTask = _sut.ShowDialogAsync(Array.Empty<string>());
            await Awaitable.NextFrameAsync();

            var candidate = await FindCandidateAsync("regression");
            await new UguiClickOperator().OperateAsync(candidate);
            await Awaitable.NextFrameAsync();
            await Click("AddButton");
            var result = await resultTask;

            Assert.That(result.IsAdded, Is.True);
            Assert.That(result.Tag, Is.EqualTo("regression"));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickCancel_TheDialogClosesWithoutReportingAnAddedTag()
        {
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            var resultTask = _sut.ShowDialogAsync(Array.Empty<string>());
            await Awaitable.NextFrameAsync();

            await TextInput("TagName", "ignored-tag");
            await Click("CancelButton");
            var result = await resultTask;

            Assert.That(result.IsAdded, Is.False);
        }

        // --- Layout ---

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheTagNameInputAndCandidateListAreWithinTheDialogPanel()
        {
            _config.Backend = new SpyBackend { TagCandidatesResult = new[] { "regression" } };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var panelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(RectTransform), "DialogPanel"), reachable: false);
            var panelRt = panelResult.GameObject.GetComponent<RectTransform>();
            var panelRect = UiLayoutUtils.GetLocalRect(panelRt, panelRt);

            var inputResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField), "TagName"));
            var inputRt = inputResult.GameObject.GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(inputRt, panelRt), panelRect),
                Is.True, "the tag-name input must fit within the dialog panel");

            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), "CandidateScroll"), reachable: false);
            var scrollRt = scrollResult.GameObject.GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(scrollRt, panelRt), panelRect),
                Is.True, "the candidate scroll area must fit within the dialog panel");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ManyCandidates_TheCandidateListStaysWithinTheDialogPanel()
        {
            _config.Backend = new SpyBackend
            {
                TagCandidatesResult = Enumerable.Range(0, 30).Select(i => $"tag-{i:00}").ToList(),
            };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var panelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(RectTransform), "DialogPanel"), reachable: false);
            var panelRt = panelResult.GameObject.GetComponent<RectTransform>();
            var panelRect = UiLayoutUtils.GetLocalRect(panelRt, panelRt);

            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), "CandidateScroll"), reachable: false);
            var scrollRt = scrollResult.GameObject.GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(scrollRt, panelRt), panelRect),
                Is.True, "the candidate scroll area must fit within the dialog panel even with many candidates");

            var scrollRect = scrollResult.GameObject.GetComponent<ScrollRect>();
            var contentResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(RectTransform), "CandidateContent"), reachable: false);
            var contentRt = contentResult.GameObject.GetComponent<RectTransform>();
            Assert.That(contentRt.rect.height, Is.GreaterThan(scrollRect.GetComponent<RectTransform>().rect.height),
                "the candidate content must overflow the viewport, making the list scrollable");

            // teardown
            await Click("CancelButton");
        }

        // --- Visual verification ---

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: the text input sits above the candidate list; the cancel button sits to the left of the add button at the bottom; the dialog is drawn on top of the underlying dialog with the blocker dimming it; candidate rows are legible and not clipped; disabled add button renders visibly grayed out; text/background contrast; typography consistent with the other dialogs and no missing glyphs")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersTheTagInputAndCandidateList()
        {
            _config.Backend = new SpyBackend { TagCandidatesResult = new[] { "regression", "ios", "crash-on-boot" } };
            _sut?.Dispose();
            _sut = new AddTagDialog(_config);
            _sut.ShowDialogAsync(Array.Empty<string>()).Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CancelButton");
        }
    }
}
