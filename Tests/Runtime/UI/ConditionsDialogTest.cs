// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using Ukai.Backends;
using Ukai.Internals;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using UnityEngine;
using UnityEngine.UI;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    [FocusGameView]
    public sealed class ConditionsDialogTest : IDisposable
    {
        private static readonly GameObjectFinder s_finder = new(0.5D);
        private static readonly GameObjectFinder s_shortFinder = new(0.2D);

        // The expected literal from the design spec: a light red that keeps the black field text legible.
        private static readonly Color InvalidDateColor = new(1f, 0.75f, 0.75f);

        // 8, not the pre-cap 6: the tag flow no longer grows the dialog past
        // TagFlowMetrics.Default.MaxVisibleRows (3 rows) -- it scrolls inside TagFlowScroll instead --
        // so the interesting condition is "more flow rows than the viewport shows at once". At the
        // ~165px cell width these tag names produce (two cells per 340-unit row), 8 tags wrap to
        // 4 rows plus the row holding the add button, comfortably past the 3-row cap.
        private const int OverflowingTagCount = 8;

        private Config _config;
        private ConditionsDialog? _sut;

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

        // Opens a fresh ConditionsDialog and returns its still-pending result task; callers drive the
        // UI (date/device/tag inputs, then OK or Cancel) and await the returned task afterward.
        private UniTask<ConditionsDialogResult> ShowAsync(SearchQuery? initial = null,
            IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>? deviceNameMap = null,
            CancellationToken cancellationToken = default)
        {
            _sut?.Dispose();
            _sut = new ConditionsDialog(_config);
            return _sut.ShowDialogAsync(initial ?? new SearchQuery(),
                deviceNameMap ?? Array.Empty<(string, string)>(), cancellationToken);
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

        // Unlike TextInput (which always fires onEndEdit via UguiTextInputOperator), this sets .text
        // directly -- the same onValueChanged-only effect as a single keystroke -- so a test can assert
        // on a field that has been typed into but not yet committed (no focus loss / Enter).
        private static async UniTask SetTextWithoutCommittingAsync(string name, string value)
        {
            var matcher = new ComponentMatcher(componentType: typeof(InputField), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher);
            Assume.That(finderResult.GameObject, Is.Not.Null, $"InputField '{name}' not found");

            finderResult.GameObject.GetComponent<InputField>().text = value;
        }

        private static async UniTask<InputField> FindInputFieldAsync(string name)
        {
            var result = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(InputField), name), reachable: false);
            return result.GameObject.GetComponent<InputField>();
        }

        private static UniTask<Button> FindButtonAsync(string name) => ListViewTestUtils.FindButtonAsync(name);

        private static async UniTask<Dropdown> FindDeviceDropdownAsync()
        {
            var result = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Dropdown), "Device"), reachable: false);
            return result.GameObject.GetComponent<Dropdown>();
        }

        private static async UniTask<GameObject> FindTagButtonAsync(string tag, bool interactable = true)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: $"Tag:{tag}");
            var finderResult = interactable
                ? await s_finder.FindByMatcherAsync(matcher, interactable: true)
                : await s_finder.FindByMatcherAsync(matcher, reachable: false);
            return finderResult.GameObject;
        }

        private static async UniTask AddTagViaDialogAsync(string tag)
        {
            await Click("AddTagButton");
            await Awaitable.NextFrameAsync();
            await TextInput("TagName", tag);
            await Click("AddButton");
            await Awaitable.NextFrameAsync();
        }

        private static List<string> CreateManyTags(int count) =>
            Enumerable.Range(0, count).Select(i => $"generated-tag-number-{i:00}").ToList();

        // reachable: false, not the default: these assert geometry only, so staying independent of
        // each control's raycast settings lets plain Text labels share the same helpers as the
        // buttons and dropdowns.
        private static async UniTask<Rect> FindLocalRectAsync(Type componentType, string name,
            RectTransform reference)
        {
            var result = await s_finder.FindByMatcherAsync(new ComponentMatcher(componentType, name),
                reachable: false);
            return UiLayoutUtils.GetLocalRect(result.GameObject.GetComponent<RectTransform>(), reference);
        }

        // --- Static labels ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheDialogTitleReadsSearchConditions()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var titleResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "DialogTitle"), reachable: false);
            Assert.That(titleResult.GameObject.GetComponent<Text>().text, Is.EqualTo("Search Conditions"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheDateLabelIsDisplayed()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var labelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "DateLabel"), reachable: false);
            Assert.That(labelResult.GameObject.GetComponent<Text>().text, Is.EqualTo("date:"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheDeviceLabelIsDisplayed()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var labelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "DeviceLabel"), reachable: false);
            Assert.That(labelResult.GameObject.GetComponent<Text>().text, Is.EqualTo("device:"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheTagLabelIsDisplayed()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var labelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "TagLabel"), reachable: false);
            Assert.That(labelResult.GameObject.GetComponent<Text>().text, Is.EqualTo("tag:"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheAddTagButtonLabelIsPlusSign()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var addButtonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), interactable: true);
            Assert.That(addButtonResult.GameObject.GetComponentInChildren<Text>().text, Is.EqualTo("+"));

            // teardown
            await Click("CancelButton");
        }

        [TestCase(true)]
        [TestCase(false)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheAddTagButtonIsInteractable(bool hasBackend)
        {
            if (hasBackend)
            {
                _config.Backend = new SpyBackend();
            }

            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var addButtonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), interactable: true);
            Assert.That(addButtonResult.GameObject, Is.Not.Null, "add-tag button should be interactable");

            // teardown
            await Click("CancelButton");
        }

        // --- Pre-population from the initial conditions ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownWithNoConditions_TheDateFieldsShowTodayAndTheOtherConditionFieldsAreEmpty()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var toField = await FindInputFieldAsync("ToDate");
            var deviceDropdown = await FindDeviceDropdownAsync();
            var tagFlow = (await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(RectTransform), "TagFlow"), reachable: false)).GameObject;

            var today = DateTime.Today.ToString(DateRangeRules.Format);
            Assert.That(fromField.text, Is.EqualTo(today), "from-date field");
            Assert.That(toField.text, Is.EqualTo(today), "to-date field");
            Assert.That(deviceDropdown.options[deviceDropdown.value].text, Is.EqualTo("All"), "device selection");
            Assert.That(tagFlow.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Tag:")),
                Is.Empty, "no tag cell should be displayed");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownWithOnlyALowerDateBound_TheFromDateFieldShowsThatDateAndTheToDateFieldShowsToday()
        {
            ShowAsync(new SearchQuery(from: new DateTime(2026, 1, 2))).Forget();
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var toField = await FindInputFieldAsync("ToDate");

            Assert.That(fromField.text, Is.EqualTo("2026/01/02"), "from-date field");
            Assert.That(toField.text, Is.EqualTo(DateTime.Today.ToString(DateRangeRules.Format)), "to-date field");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownWithOnlyAnUpperDateBound_TheToDateFieldShowsThatDateAndTheFromDateFieldShowsToday()
        {
            ShowAsync(new SearchQuery(to: new DateTime(2026, 1, 3))).Forget();
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var toField = await FindInputFieldAsync("ToDate");

            Assert.That(toField.text, Is.EqualTo("2026/01/03"), "to-date field");
            Assert.That(fromField.text, Is.EqualTo(DateTime.Today.ToString(DateRangeRules.Format)), "from-date field");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheDeviceDropdownShowsAllPlusTheSuppliedDeviceNames()
        {
            ShowAsync(deviceNameMap: new[] { ("device-1", "Alice"), ("device-2", "Bob") }).Forget();
            await Awaitable.NextFrameAsync();

            var deviceDropdown = await FindDeviceDropdownAsync();
            Assert.That(deviceDropdown.options.Select(o => o.text), Is.EqualTo(new[] { "All", "Alice", "Bob" }));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownWithADeviceInTheDeviceNameMap_TheDeviceDropdownSelectsThatDevicesName()
        {
            ShowAsync(new SearchQuery(deviceUniqueIdentifier: "device-1"),
                new[] { ("device-1", "Alice") }).Forget();
            await Awaitable.NextFrameAsync();

            var deviceDropdown = await FindDeviceDropdownAsync();
            Assert.That(deviceDropdown.options[deviceDropdown.value].text, Is.EqualTo("Alice"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownWithADeviceNotInTheDeviceNameMap_TheDeviceDropdownSelectionIsAll()
        {
            ShowAsync(new SearchQuery(deviceUniqueIdentifier: "device-99"),
                new[] { ("device-1", "Alice") }).Forget();
            await Awaitable.NextFrameAsync();

            var deviceDropdown = await FindDeviceDropdownAsync();
            Assert.That(deviceDropdown.options[deviceDropdown.value].text, Is.EqualTo("All"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownWithADateRange_TheDateFieldsShowThoseDatesInSlashSeparatedFormat()
        {
            ShowAsync(new SearchQuery(from: new DateTime(2026, 1, 2), to: new DateTime(2026, 1, 3))).Forget();
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var toField = await FindInputFieldAsync("ToDate");

            Assert.That(fromField.text, Is.EqualTo("2026/01/02"), "from-date field");
            Assert.That(toField.text, Is.EqualTo("2026/01/03"), "to-date field");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownWithTags_EachTagIsDisplayedInTheFlow()
        {
            ShowAsync(new SearchQuery(tags: new[] { "regression", "ios" })).Forget();
            await Awaitable.NextFrameAsync();

            var regressionTag = await FindTagButtonAsync("regression");
            var iosTag = await FindTagButtonAsync("ios");

            Assert.That(regressionTag, Is.Not.Null);
            Assert.That(iosTag, Is.Not.Null);

            // teardown
            await Click("CancelButton");
        }

        // --- OK button date-range gating ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClearTheDateFields_TheOkButtonIsInteractable()
        {
            // Opens with both bounds set (rather than the now-prefilled-with-today blank open) so
            // clearing is an observable transition both before and after the date-completion change.
            ShowAsync(new SearchQuery(from: new DateTime(2026, 1, 2), to: new DateTime(2026, 1, 3))).Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "");
            await TextInput("ToDate", "");
            await Awaitable.NextFrameAsync();

            var okButton = await FindButtonAsync("OkButton");
            Assert.That(okButton.interactable, Is.True);

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterInvalidDateText_TheOkButtonIsNotInteractable(
            [Values("FromDate", "ToDate")] string fieldName,
            [Values("   ", "2026/13/45", "2026-01-02")]
            string text)
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput(fieldName, text);
            await Awaitable.NextFrameAsync();

            var okButton = await FindButtonAsync("OkButton");
            Assert.That(okButton.interactable, Is.False);

            // teardown
            await Click("CancelButton");
        }

        [TestCase("FromDate", "ToDate")]
        [TestCase("ToDate", "FromDate")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterInvalidDateText_ThatDateFieldsBackgroundIsTheInvalidDateColor(
            string editedFieldName, string otherFieldName)
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var editedField = await FindInputFieldAsync(editedFieldName);
            var otherField = await FindInputFieldAsync(otherFieldName);
            var otherOriginalColor = otherField.image.color;

            await TextInput(editedFieldName, "2026/13/45");
            await Awaitable.NextFrameAsync();

            Assert.That(editedField.image.color, Is.EqualTo(InvalidDateColor), "edited field background");
            Assert.That(otherField.image.color, Is.EqualTo(otherOriginalColor), "other field background");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterValidDateTextAfterInvalidDateText_TheOkButtonIsInteractable()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "not-a-date");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "2026/01/02");
            await Awaitable.NextFrameAsync();

            var okResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            Assert.That(okResult.GameObject, Is.Not.Null, "OkButton should be interactable again");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterValidDateTextAfterInvalidDateText_ThatDateFieldsBackgroundReturnsToItsOriginalColor()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var originalColor = fromField.image.color;

            await TextInput("FromDate", "not-a-date");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "2026/01/02");
            await Awaitable.NextFrameAsync();

            Assert.That(fromField.image.color, Is.EqualTo(originalColor));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClearDateTextAfterInvalidDateText_TheOkButtonIsInteractable()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "not-a-date");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "");
            await Awaitable.NextFrameAsync();

            var okResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            Assert.That(okResult.GameObject, Is.Not.Null, "OkButton should be interactable again");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClearDateTextAfterInvalidDateText_ThatDateFieldsBackgroundReturnsToItsOriginalColor()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var originalColor = fromField.image.color;

            await TextInput("FromDate", "not-a-date");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "");
            await Awaitable.NextFrameAsync();

            Assert.That(fromField.image.color, Is.EqualTo(originalColor));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterFromDateLaterThanToDate_TheOkButtonIsNotInteractable()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "2026/01/03");
            await TextInput("ToDate", "2026/01/02");
            await Awaitable.NextFrameAsync();

            var okButton = await FindButtonAsync("OkButton");
            Assert.That(okButton.interactable, Is.False);

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterFromDateLaterThanToDate_BothDateFieldsKeepTheirOriginalBackgroundColor()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var toField = await FindInputFieldAsync("ToDate");
            var fromOriginalColor = fromField.image.color;
            var toOriginalColor = toField.image.color;

            await TextInput("FromDate", "2026/01/03");
            await TextInput("ToDate", "2026/01/02");
            await Awaitable.NextFrameAsync();

            Assert.That(fromField.image.color, Is.EqualTo(fromOriginalColor), "from-date field background");
            Assert.That(toField.image.color, Is.EqualTo(toOriginalColor), "to-date field background");

            // teardown
            await Click("CancelButton");
        }

        // --- R5: yyyy/M/d and M/d completion on commit ---

        [TestCase("FromDate")]
        [TestCase("ToDate")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterASingleDigitMonthAndDayDateAndCommit_ThatDateFieldShowsTheZeroPaddedDate(
            string fieldName)
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput(fieldName, "2026/8/5");
            await Awaitable.NextFrameAsync();

            var field = await FindInputFieldAsync(fieldName);
            Assert.That(field.text, Is.EqualTo("2026/08/05"));

            // teardown
            await Click("CancelButton");
        }

        [TestCase("FromDate")]
        [TestCase("ToDate")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterAMonthAndDayOnlyDateAndCommit_ThatDateFieldShowsThatDateInTheCurrentYear(
            string fieldName)
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput(fieldName, "8/5");
            await Awaitable.NextFrameAsync();

            var field = await FindInputFieldAsync(fieldName);
            var expected = new DateTime(DateTime.Today.Year, 8, 5).ToString(DateRangeRules.Format);
            Assert.That(field.text, Is.EqualTo(expected));

            // teardown
            await Click("CancelButton");
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("2026-01-02")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterTextThatIsNotAValidDateAndCommit_ThatDateFieldStillShowsTheEnteredText(string text)
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", text);
            await Awaitable.NextFrameAsync();

            var field = await FindInputFieldAsync("FromDate");
            Assert.That(field.text, Is.EqualTo(text));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterAShorthandDateWithoutCommitting_ThatDateFieldStillShowsTheEnteredText()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await SetTextWithoutCommittingAsync("FromDate", "8/5");
            await Awaitable.NextFrameAsync();

            var field = await FindInputFieldAsync("FromDate");
            Assert.That(field.text, Is.EqualTo("8/5"));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkAfterEnteringAMonthAndDayOnlyDate_TheReturnedConditionsHaveThatDateInTheCurrentYear()
        {
            var resultTask = ShowAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "8/5");
            await Awaitable.NextFrameAsync();

            await Click("OkButton");
            var result = await resultTask;

            Assert.That(result.Conditions!.From, Is.EqualTo(new DateTime(DateTime.Today.Year, 8, 5)));
        }

        // --- Tags ---

        [TestCase(true)]
        [TestCase(false)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickAddTagButton_ShowsTheAddTagDialog(bool hasBackend)
        {
            if (hasBackend)
            {
                _config.Backend = new SpyBackend();
            }

            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("AddTagButton");
            await Awaitable.NextFrameAsync();

            // AddButton is non-interactable on open with blank input (TagRules.CanAdd), so its
            // presence -- not its interactable state -- is what proves the dialog opened.
            var addButtonResult = await s_shortFinder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddButton"), reachable: false);
            Assert.That(addButtonResult.GameObject, Is.Not.Null, "AddTagDialog should be displayed");

            // teardown
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagAddedFromTheAddTagDialog_TheTagIsDisplayedInTheFlow()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("regression");

            var tag = await FindTagButtonAsync("regression");
            Assert.That(tag, Is.Not.Null);

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickTag_NoConfirmDialogIsShown()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("regression");
            await Click("Tag:regression");
            await Awaitable.NextFrameAsync();

            Exception? caughtEx = null;
            try
            {
                await s_shortFinder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), "ConfirmButton"), interactable: true);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "removing a condition tag should not ask for confirmation");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickTag_TheTagIsNoLongerDisplayed()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("regression");
            await Click("Tag:regression");
            await Awaitable.NextFrameAsync();

            Exception? caughtEx = null;
            try
            {
                await s_shortFinder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), "Tag:regression"), reachable: false);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "the clicked tag should no longer be displayed");

            // teardown
            await Click("CancelButton");
        }

        // --- OK / Cancel results ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOk_ReturnsTheEnteredConditionsAsApplied()
        {
            var resultTask = ShowAsync(deviceNameMap: new[] { ("device-1", "Alice") });
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "2026/01/02");
            await TextInput("ToDate", "2026/01/03");
            var deviceDropdown = await FindDeviceDropdownAsync();
            deviceDropdown.value = 1; // "Alice"
            await Awaitable.NextFrameAsync();
            await AddTagViaDialogAsync("regression");

            await Click("OkButton");
            var result = await resultTask;

            Assert.That(result.IsApplied, Is.True);
            Assert.That(result.Conditions!.From, Is.EqualTo(new DateTime(2026, 1, 2)), "From");
            Assert.That(result.Conditions!.To, Is.EqualTo(new DateTime(2026, 1, 3)), "To");
            Assert.That(result.Conditions!.DeviceUniqueIdentifier, Is.EqualTo("device-1"), "DeviceUniqueIdentifier");
            Assert.That(result.Conditions!.Tags, Is.EquivalentTo(new[] { "regression" }), "Tags");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkWithTheAllDeviceOptionSelected_TheReturnedConditionsHaveNoDeviceRestriction()
        {
            var resultTask = ShowAsync(deviceNameMap: new[] { ("device-1", "Alice") });
            await Awaitable.NextFrameAsync();

            // "All" is the default selection.
            await Click("OkButton");
            var result = await resultTask;

            Assert.That(result.Conditions!.DeviceUniqueIdentifier, Is.Null);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickOkAfterClearingTheDateFields_TheReturnedConditionsHaveNoDateBounds()
        {
            // Opens with both bounds set (rather than the now-prefilled-with-today blank open) so
            // clearing is an observable transition both before and after the date-completion change.
            var resultTask = ShowAsync(new SearchQuery(from: new DateTime(2026, 1, 2), to: new DateTime(2026, 1, 3)));
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "");
            await TextInput("ToDate", "");
            await Awaitable.NextFrameAsync();

            await Click("OkButton");
            var result = await resultTask;

            Assert.That(result.Conditions!.From, Is.Null, "From");
            Assert.That(result.Conditions!.To, Is.Null, "To");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickCancel_ReturnsCancelled()
        {
            var resultTask = ShowAsync();
            await Awaitable.NextFrameAsync();

            await Click("CancelButton");
            var result = await resultTask;

            Assert.That(result.IsApplied, Is.False, "IsApplied");
            Assert.That(result.Conditions, Is.Null, "Conditions");
        }

        // --- Layout ---

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_LayoutIsCorrect()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();
            var bgRect = UiLayoutUtils.GetLocalRect(bgRt, bgRt);

            var controls = new (Type ComponentType, string Name)[]
            {
                (typeof(Text), "DateLabel"), (typeof(InputField), "FromDate"), (typeof(InputField), "ToDate"),
                (typeof(Text), "DateSeparator"),
                (typeof(Text), "DeviceLabel"), (typeof(Dropdown), "Device"),
                (typeof(Text), "TagLabel"), (typeof(Button), "AddTagButton"),
                (typeof(Button), "OkButton"), (typeof(Button), "CancelButton"),
            };

            var controlRects = new List<(string Name, Rect Rect)>();
            foreach (var (componentType, name) in controls)
            {
                var rect = await FindLocalRectAsync(componentType, name, bgRt);
                Assert.That(UiLayoutUtils.IsWithin(rect, bgRect), Is.True,
                    $"'{name}' must fit within the dialog background");
                controlRects.Add((name, rect));
            }

            for (var i = 0; i < controlRects.Count; i++)
            {
                for (var j = i + 1; j < controlRects.Count; j++)
                {
                    Assert.That(controlRects[i].Rect.Overlaps(controlRects[j].Rect), Is.False,
                        $"'{controlRects[i].Name}' must not overlap '{controlRects[j].Name}'");
                }
            }

            var canvasResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Canvas), "UkaiCanvas"), reachable: false);
            var canvasRt = canvasResult.GameObject.GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(bgRt, canvasRt), canvasRt.rect), Is.True,
                "the dialog background must fit within the canvas");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task MoreTagsThanTheTagAreaShowsAtOnce_LayoutIsCorrect()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            var tags = CreateManyTags(OverflowingTagCount);
            foreach (var tag in tags)
            {
                await AddTagViaDialogAsync(tag);
            }

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();
            var bgRect = UiLayoutUtils.GetLocalRect(bgRt, bgRt);

            // Only the cells intersecting the tag scroll viewport are visible; cells scrolled past it
            // are masked, so geometric assertions on them would test nothing the user can see.
            var tagScrollRect = await FindLocalRectAsync(typeof(ScrollRect), "TagFlowScroll", bgRt);
            var flowRects = new List<(string Name, Rect Rect)>();
            foreach (var tag in tags)
            {
                var tagRt = (await FindTagButtonAsync(tag, interactable: false)).GetComponent<RectTransform>();
                var tagRect = UiLayoutUtils.GetLocalRect(tagRt, bgRt);
                if (tagRect.Overlaps(tagScrollRect))
                {
                    flowRects.Add(($"tag cell '{tag}'", tagRect));
                }
            }

            Assume.That(flowRects, Is.Not.Empty, "at least one tag cell should be visible in the tag area");

            flowRects.Add(("add-tag button", await FindLocalRectAsync(typeof(Button), "AddTagButton", bgRt)));

            foreach (var flow in flowRects)
            {
                Assert.That(UiLayoutUtils.IsWithin(flow.Rect, bgRect), Is.True,
                    $"{flow.Name} must fit within the dialog background");
            }

            foreach (var (componentType, name) in new[]
                     {
                         (typeof(Button), "OkButton"), (typeof(Button), "CancelButton"),
                     })
            {
                var belowRect = await FindLocalRectAsync(componentType, name, bgRt);
                Assert.That(UiLayoutUtils.IsWithin(belowRect, bgRect), Is.True,
                    $"'{name}' must fit within the dialog background");
                foreach (var flow in flowRects)
                {
                    Assert.That(flow.Rect.Overlaps(belowRect), Is.False,
                        $"{flow.Name} must not overlap '{name}'");
                }
            }

            var canvasResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Canvas), "UkaiCanvas"), reachable: false);
            var canvasRt = canvasResult.GameObject.GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(bgRt, canvasRt), canvasRt.rect), Is.True,
                "the dialog background must still fit within the canvas");

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheActionButtonLabelsHaveSufficientContrastAgainstTheButtonBackground()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var buttonNames = new[] { "OkButton", "CancelButton" };
            var labelColors = new Color[buttonNames.Length];
            for (var i = 0; i < buttonNames.Length; i++)
            {
                var button = await FindButtonAsync(buttonNames[i]);
                labelColors[i] = button.GetComponentInChildren<Text>().color;
            }

            // White-on-white fails contrast: label R > 0.9 is considered white-on-white (insufficient).
            // Sufficient contrast means the label is dark (luminance < 0.3).
            Assert.That(labelColors, Has.All.Matches<Color>(c => c.r < 0.3f && c.g < 0.3f && c.b < 0.3f));

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("Acceptance")]
        [Timeout(10000)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ElementBehindDialog_CannotBeClickedThrough()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            // Place an interactable button at the bottom-left corner of the screen, outside the
            // centered dialog body, inside UkaiCanvas so it shares the same render space. Before the
            // scrim is added the corner is uncovered and the button is reachable; after the
            // full-screen scrim Image is added the button becomes blocked.
            var ukaiCanvasResult = await s_finder.FindByNameAsync("UkaiCanvas", reachable: false);
            var canvas = ukaiCanvasResult.GameObject.GetComponent<Canvas>();
            var go = new GameObject("BackgroundButton");
            var rt = go.AddComponent<RectTransform>();
            go.transform.SetParent(canvas.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(80, 30);
            rt.anchoredPosition = new Vector2(50, 30);
            go.AddComponent<Image>();
            go.AddComponent<Button>();
            go.transform.SetAsFirstSibling();

            await Awaitable.NextFrameAsync();

            // The background button should NOT be reachable while ConditionsDialog is shown (scrim blocks it).
            TimeoutException? caughtEx = null;
            try
            {
                await s_shortFinder.FindByNameAsync("BackgroundButton", reachable: true);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "BackgroundButton behind ConditionsDialog should be unreachable");

            // teardown
            await Click("CancelButton");
        }

        // --- Visual verification ---

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: the title, then the date row with the empty from-date and to-date fields side by side separated by the \"-\" separator, the device row, and the tag row with the \"+\" add-tag button are drawn in that order, with the cancel and ok buttons on the bottom row; every element is within the dialog and the dialog within the screen; text/background contrast; font size, style and family consistent across row labels and buttons; no missing glyphs; no sprite distortion or unintended clipping")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersTheDateDeviceAndTagRows()
        {
            ShowAsync(deviceNameMap: new[] { ("device-1", "Alice") }).Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: the edited date field renders with a pale red background that keeps its black text legible, the other date field keeps its normal background, and the disabled ok button renders grayed out")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterInvalidDateText_RendersThatDateFieldAsInvalid()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "2026/13/45");
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CancelButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: tag cells render inside the scrollable tag area with the \"+\" add-tag button at the end of the last tag row; the area scrolls and draws a scrollbar instead of growing; the device row above and the ok/cancel row below stay in place; tag text/background contrast; typography consistent with the other dialog controls")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task WithMoreTagsThanTheTagAreaShowsAtOnce_RendersTheScrollingTagFlow()
        {
            ShowAsync().Forget();
            await Awaitable.NextFrameAsync();

            // More tags than the tag area shows at once, so the screenshot captures the scrolling state.
            foreach (var tag in CreateManyTags(OverflowingTagCount))
            {
                await AddTagViaDialogAsync(tag);
            }

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CancelButton");
        }
    }
}
