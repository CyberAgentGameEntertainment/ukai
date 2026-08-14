// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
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
using Ukai.Datastore;
using Ukai.Internals;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    [FocusGameView]
    public sealed class DownloadDialogTest : IDisposable
    {
        private static readonly GameObjectFinder s_finder = new(0.5D);

        // The expected literal from the design spec: a light red that keeps the black field text legible.
        private static readonly Color InvalidDateColor = new(1f, 0.75f, 0.75f);

        private Config _config;
        private DownloadDialog? _sut;
        private string _originalBaseDirectory;
        private string _baseDirectory;

        public void Dispose()
        {
            _sut?.Dispose();
            _sut = null;
        }

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            _originalBaseDirectory = Config.BaseDirectory;
            _baseDirectory = Path.Combine(Path.GetDirectoryName(PathHelper.CreateTemporaryFilePath("yaml"))!,
                "base-" + Guid.NewGuid().ToString("N"));
            Config.BaseDirectory = _baseDirectory;
            _config = new Config
                { TagCandidates = new TagCandidateCache() }; // isolate from the process-wide Shared instance
        }

        [TearDown]
        public void TearDown()
        {
            _sut?.Dispose();
            _sut = null;
            Config.BaseDirectory = _originalBaseDirectory;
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

        private static Metadata CreateSearchResultMetadata(string deviceUniqueIdentifier, string title,
            string deviceName = "")
        {
            return new Metadata
            {
                Title = title,
                CaptureConditions = new InitializeAction
                {
                    DeviceUniqueIdentifier = deviceUniqueIdentifier,
                    DeviceName = deviceName,
                    CaptureDateTime = new DateTime(2026, 1, 1),
                },
            };
        }

        private static async UniTask ExpectErrorDialogAndDismissAsync(string assertMessage)
        {
            var errorResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            Assert.That(errorResult.GameObject, Is.Not.Null, assertMessage);

            await Click("OkButton");
            await Awaitable.NextFrameAsync();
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

        private static UniTask<Button> FindButtonAsync(string name) => ListViewTestUtils.FindButtonAsync(name);

        private static async UniTask<InputField> FindInputFieldAsync(string name)
        {
            var result = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(InputField), name), reachable: false);
            return result.GameObject.GetComponent<InputField>();
        }

        // --- Result row helpers ---

        // (DeviceUniqueIdentifier, CaptureDateTime) is the backend's row identity, so the row name
        // composed from both is structurally unique.
        private static string ResultRowName(Metadata metadata) =>
            $"Result:{metadata.CaptureConditions.DeviceUniqueIdentifier}:" +
            metadata.CaptureConditions.CaptureDateTime.ToString(Config.CaptureTimestampFormat);

        // Thin adapters over ListViewTestUtils: they bind this dialog's scroll/content names and the
        // Metadata-to-row-name mapping once, so test bodies keep the domain vocabulary.
        private static UniTask<GameObject> FindResultRowAsync(Metadata metadata) =>
            ListViewTestUtils.FindRowAsync(ResultRowName(metadata));

        private static UniTask ToggleResultRowAsync(Metadata metadata) =>
            ListViewTestUtils.ToggleRowAsync("ResultsScroll", ResultRowName(metadata));

        private static (string Title, string DeviceName) GetRowTexts(GameObject row) =>
            ListViewTestUtils.GetRowTexts(row);

        private static UniTask<List<Toggle>> GetResultRowTogglesAsync() =>
            ListViewTestUtils.GetRowTogglesAsync("ResultsContent");

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_FetchesDeviceNameMapAndOverwritesLocalTsv()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-1", "Alice"), ("device-2", "Bob") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.WasFetchDeviceNameMapAsyncCalled, Is.True);
            Assert.That(File.Exists(DeviceNameMap.DefaultPath), Is.True);
            var loaded = DeviceNameMap.Load(DeviceNameMap.DefaultPath);
            Assert.That(loaded.Entries, Is.EquivalentTo(spyBackend.DeviceNameMapResult));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_DeviceDropdownShowsAllPlusDeviceNames()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-1", "Alice"), ("device-2", "Bob") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var deviceResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Dropdown), "Device"));
            var deviceDropdown = deviceResult.GameObject.GetComponent<Dropdown>();

            Assert.That(deviceDropdown.options[0].text, Is.EqualTo("All"));
            Assert.That(deviceDropdown.options.Count, Is.EqualTo(3));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheDeviceLabelIsDisplayed()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var labelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "DeviceLabel"), reachable: false);
            Assert.That(labelResult.GameObject.GetComponent<Text>().text, Is.EqualTo("device:"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheQueryLabelIsDisplayed()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var labelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "QueryLabel"), reachable: false);
            Assert.That(labelResult.GameObject.GetComponent<Text>().text, Is.EqualTo("query:"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task FetchDeviceNameMapFails_LogsErrorAndFallsBackToLocalTsv()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DeviceNameMap.DefaultPath)!);
            await File.WriteAllTextAsync(DeviceNameMap.DefaultPath, "existing-device\tExisting Name\n");
            var spyBackend = new SpyBackend { FetchDeviceNameMapAsyncException = new BackendException("fetch failed") };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: fetch failed"));

            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await ExpectErrorDialogAndDismissAsync("ErrorDialog should appear when fetching device names fails");

            var deviceResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Dropdown), "Device"));
            var deviceDropdown = deviceResult.GameObject.GetComponent<Dropdown>();
            Assert.That(deviceDropdown.options.Select(o => o.text), Does.Contain("Existing Name"),
                "device dropdown should fall back to the local TSV cache after the error dialog is dismissed");

            // teardown
            await Click("CloseButton");
        }

        // --- Date range inputs ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheDateLabelIsDisplayed()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var labelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "DateLabel"), reachable: false);
            Assert.That(labelResult.GameObject.GetComponent<Text>().text, Is.EqualTo("date:"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_BothDateFieldsAreEmpty()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var toField = await FindInputFieldAsync("ToDate");

            Assert.That(fromField.text, Is.Empty, "from-date field");
            Assert.That(toField.text, Is.Empty, "to-date field");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_WithEmptyDateFields_TheSearchButtonIsInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var searchButton = await FindButtonAsync("SearchButton");
            Assert.That(searchButton.interactable, Is.True);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterInvalidDateText_TheSearchButtonIsNotInteractable(
            [Values("FromDate", "ToDate")] string fieldName,
            [Values("   ", "2026/13/45", "2026-01-02")]
            string text)
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput(fieldName, text);
            await Awaitable.NextFrameAsync();

            var searchButton = await FindButtonAsync("SearchButton");
            Assert.That(searchButton.interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [TestCase("FromDate", "ToDate")]
        [TestCase("ToDate", "FromDate")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterInvalidDateText_ThatDateFieldsBackgroundIsTheInvalidDateColor(
            string editedFieldName, string otherFieldName)
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var editedField = await FindInputFieldAsync(editedFieldName);
            var otherField = await FindInputFieldAsync(otherFieldName);
            var otherOriginalColor = otherField.image.color;

            await TextInput(editedFieldName, "2026/13/45");
            await Awaitable.NextFrameAsync();

            Assert.That(editedField.image.color, Is.EqualTo(InvalidDateColor), "edited field background");
            Assert.That(otherField.image.color, Is.EqualTo(otherOriginalColor), "other field background");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterValidDateTextAfterInvalidDateText_ThatDateFieldsBackgroundReturnsToItsOriginalColor()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var originalColor = fromField.image.color;

            await TextInput("FromDate", "not-a-date");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "2026/01/02");
            await Awaitable.NextFrameAsync();

            Assert.That(fromField.image.color, Is.EqualTo(originalColor));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterValidDateTextAfterInvalidDateText_TheSearchButtonIsInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "not-a-date");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "2026/01/02");
            await Awaitable.NextFrameAsync();

            var searchResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), interactable: true);
            Assert.That(searchResult.GameObject, Is.Not.Null, "SearchButton should be interactable again");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClearDateTextAfterInvalidDateText_TheSearchButtonIsInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "not-a-date");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "");
            await Awaitable.NextFrameAsync();

            var searchResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), interactable: true);
            Assert.That(searchResult.GameObject, Is.Not.Null, "SearchButton should be interactable again");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClearDateTextAfterInvalidDateText_ThatDateFieldsBackgroundReturnsToItsOriginalColor()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var originalColor = fromField.image.color;

            await TextInput("FromDate", "not-a-date");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "");
            await Awaitable.NextFrameAsync();

            Assert.That(fromField.image.color, Is.EqualTo(originalColor));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterFromDateLaterThanToDate_TheSearchButtonIsNotInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "2026/01/03");
            await TextInput("ToDate", "2026/01/02");
            await Awaitable.NextFrameAsync();

            var searchButton = await FindButtonAsync("SearchButton");
            Assert.That(searchButton.interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterFromDateLaterThanToDate_BothDateFieldsKeepTheirOriginalBackgroundColor()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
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
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchWithADateRange_PassesThatDateRangeToTheBackendSearch()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "2026/01/02");
            await TextInput("ToDate", "2026/01/03");
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.CapturedSearchQuery?.From, Is.EqualTo(new DateTime(2026, 1, 2)), "From");
            Assert.That(spyBackend.CapturedSearchQuery?.To, Is.EqualTo(new DateTime(2026, 1, 3)), "To");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchWithEmptyDateFields_PassesNullAsBothBounds()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.CapturedSearchQuery, Is.Not.Null, "search query");
            Assert.That(spyBackend.CapturedSearchQuery!.From, Is.Null, "From");
            Assert.That(spyBackend.CapturedSearchQuery!.To, Is.Null, "To");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchWithOnlyFromDate_PassesNullAsTheToBound()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "2026/01/02");
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.CapturedSearchQuery?.From, Is.EqualTo(new DateTime(2026, 1, 2)), "From");
            Assert.That(spyBackend.CapturedSearchQuery?.To, Is.Null, "To");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: the edited date field is filled with the invalid-date color while the other date field keeps its normal background; the entered date text stays legible against that fill and is not clipped; the search button renders grayed out; text/background contrast")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task EnterInvalidDateText_RendersThatDateFieldAsInvalid()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("FromDate", "2026/13/45");
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CloseButton");
        }

        // --- Search results list ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheMetadataTextIsNotInTheDialog()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var texts = bgResult.GameObject.GetComponentsInChildren<Text>(true);

            Assert.That(texts, Has.None.Matches<Text>(t => t.name == "Metadata"),
                "the metadata Text should no longer exist in the dialog");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheResultsDropdownIsNotInTheDialog()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var dropdowns = bgResult.GameObject.GetComponentsInChildren<Dropdown>(true);

            Assert.That(dropdowns, Has.None.Matches<Dropdown>(d => d.name == "Results"),
                "the results Dropdown should no longer exist in the dialog");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearch_EachResultRowShowsTheTitleAndTheDeviceName()
        {
            var metadataA = CreateSearchResultMetadata("device-1", "Alpha Capture", "DeviceAlpha");
            var metadataB = CreateSearchResultMetadata("device-2", "Beta Capture", "DeviceBeta");
            var spyBackend = new SpyBackend { SearchResult = new[] { metadataA, metadataB } };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            // FindResultRowAsync resolves rows by the identity-derived name, so a found row proves the
            // row is identified by the result's device unique identifier and capture date-time.
            var rowA = await FindResultRowAsync(metadataA);
            var rowB = await FindResultRowAsync(metadataB);
            var (titleA, deviceNameA) = GetRowTexts(rowA);
            var (titleB, deviceNameB) = GetRowTexts(rowB);

            Assert.That(titleA, Is.EqualTo("Alpha Capture"), "first row title");
            Assert.That(deviceNameA, Is.EqualTo("DeviceAlpha"), "first row device name");
            Assert.That(titleB, Is.EqualTo("Beta Capture"), "second row title");
            Assert.That(deviceNameB, Is.EqualTo("DeviceBeta"), "second row device name");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchAgainAfterCheckingResultRows_NoResultRowIsChecked()
        {
            var metadata = CreateSearchResultMetadata("device-1", "Found Capture");
            var spyBackend = new SpyBackend { SearchResult = new[] { metadata } };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadata);
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var toggles = await GetResultRowTogglesAsync();
            var downloadButton = await FindButtonAsync("DownloadButton");

            Assert.That(toggles, Has.All.Matches<Toggle>(t => !t.isOn), "row toggles");
            Assert.That(downloadButton.interactable, Is.False, "DownloadButton");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSelectAllButton_EveryResultRowToggleIsOn()
        {
            var spyBackend = new SpyBackend
            {
                SearchResult = new[]
                {
                    CreateSearchResultMetadata("device-1", "Alpha Capture"),
                    CreateSearchResultMetadata("device-2", "Beta Capture"),
                },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await Click("SelectAllButton");
            await Awaitable.NextFrameAsync();

            var toggles = await GetResultRowTogglesAsync();

            Assert.That(toggles, Has.All.Matches<Toggle>(t => t.isOn));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSelectAllButtonThenDeselectAllButton_EveryResultRowToggleIsOff()
        {
            var spyBackend = new SpyBackend
            {
                SearchResult = new[]
                {
                    CreateSearchResultMetadata("device-1", "Alpha Capture"),
                    CreateSearchResultMetadata("device-2", "Beta Capture"),
                },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await Click("SelectAllButton");
            await Awaitable.NextFrameAsync();
            await Click("DeselectAllButton");
            await Awaitable.NextFrameAsync();

            var toggles = await GetResultRowTogglesAsync();

            Assert.That(toggles, Has.All.Matches<Toggle>(t => !t.isOn));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchWithDeviceSelected_PassesSelectedDeviceToSearchAsync()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-1", "Alice") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var deviceResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Dropdown), "Device"));
            var deviceDropdown = deviceResult.GameObject.GetComponent<Dropdown>();
            deviceDropdown.value = 1; // first device entry (index 0 is "All")
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.SearchedDeviceUniqueIdentifier, Is.EqualTo("device-1"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchWithAllSelected_PassesNullDeviceToSearchAsync()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-1", "Alice") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            // "All" is the default selection.
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.WasSearchAsyncCalled, Is.True);
            Assert.That(spyBackend.SearchedDeviceUniqueIdentifier, Is.Null);

            // teardown
            await Click("CloseButton");
        }

        // --- Download ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task NoResultRowIsChecked_TheDownloadButtonIsNotInteractable()
        {
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { CreateSearchResultMetadata("device-1", "Found Capture") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var downloadButton = await FindButtonAsync("DownloadButton");
            Assert.That(downloadButton.interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CheckAResultRow_TheDownloadButtonIsInteractable()
        {
            var metadata = CreateSearchResultMetadata("device-1", "Found Capture");
            var spyBackend = new SpyBackend { SearchResult = new[] { metadata } };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadata);
            await Awaitable.NextFrameAsync();

            var downloadButton = await FindButtonAsync("DownloadButton");
            Assert.That(downloadButton.interactable, Is.True);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CheckAResultRowThenUncheckIt_TheDownloadButtonIsNotInteractable()
        {
            var metadata = CreateSearchResultMetadata("device-1", "Found Capture");
            var spyBackend = new SpyBackend { SearchResult = new[] { metadata } };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadata);
            await ToggleResultRowAsync(metadata);
            await Awaitable.NextFrameAsync();

            var downloadButton = await FindButtonAsync("DownloadButton");
            Assert.That(downloadButton.interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DownloadInProgress_TheActionButtonsAreNotInteractable()
        {
            var metadata = CreateSearchResultMetadata("device-1", "Found Capture");
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { metadata },
                DownloadGate = new UniTaskCompletionSource(),
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadata);
            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            Assert.That((await FindButtonAsync("SearchButton")).interactable, Is.False, "SearchButton");
            Assert.That((await FindButtonAsync("DownloadButton")).interactable, Is.False, "DownloadButton");
            Assert.That((await FindButtonAsync("SelectAllButton")).interactable, Is.False, "SelectAllButton");
            Assert.That((await FindButtonAsync("DeselectAllButton")).interactable, Is.False, "DeselectAllButton");

            // teardown
            spyBackend.DownloadGate!.TrySetResult();
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickDownload_TheCheckedItemIsDownloadedToItsDeviceDirectory()
        {
            var metadata = CreateSearchResultMetadata("device-1", "Found Capture");
            var spyBackend = new SpyBackend { SearchResult = new[] { metadata } };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadata);
            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.DownloadCalls, Has.Count.EqualTo(1), "download call count");
            Assert.That(spyBackend.DownloadCalls[0].DestinationDirectory,
                Is.EqualTo(Path.Combine(_baseDirectory, "device-1")), "destination directory");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickDownloadWithMultipleResultRowsChecked_EveryCheckedItemIsDownloaded()
        {
            var metadataA = CreateSearchResultMetadata("device-1", "Alpha Capture");
            var metadataB = CreateSearchResultMetadata("device-2", "Beta Capture");
            var spyBackend = new SpyBackend { SearchResult = new[] { metadataA, metadataB } };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadataA);
            await ToggleResultRowAsync(metadataB);
            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.DownloadCalls.Select(c => c.Metadata),
                Is.EquivalentTo(new[] { metadataA, metadataB }));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CheckAnotherResultRowWhileDownloading_OnlyTheOriginallyCheckedItemsAreDownloaded()
        {
            var metadataA = CreateSearchResultMetadata("device-1", "Alpha Capture");
            var metadataB = CreateSearchResultMetadata("device-2", "Beta Capture");
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { metadataA, metadataB },
                DownloadGate = new UniTaskCompletionSource(),
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadataA);
            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            // Row toggles stay operable during a download; the download set was snapshotted on click.
            await ToggleResultRowAsync(metadataB);
            await Awaitable.NextFrameAsync();

            spyBackend.DownloadGate!.TrySetResult();
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.DownloadCalls.Select(c => c.Metadata), Is.EqualTo(new[] { metadataA }));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DownloadFailsForTheFirstCheckedItem_TheRemainingCheckedItemsAreNotDownloaded()
        {
            var metadataA = CreateSearchResultMetadata("device-1", "Alpha Capture");
            var metadataB = CreateSearchResultMetadata("device-2", "Beta Capture");
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { metadataA, metadataB },
                DownloadAsyncException = new BackendException("download failed"),
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadataA);
            await ToggleResultRowAsync(metadataB);

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: download failed"));

            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.DownloadCalls.Select(c => c.Metadata), Is.EqualTo(new[] { metadataA }));

            // teardown
            await ExpectErrorDialogAndDismissAsync("ErrorDialog should appear when download fails");
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DownloadFails_TheCheckedResultRowsRemainChecked()
        {
            var metadataA = CreateSearchResultMetadata("device-1", "Alpha Capture");
            var metadataB = CreateSearchResultMetadata("device-2", "Beta Capture");
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { metadataA, metadataB },
                DownloadAsyncException = new BackendException("download failed"),
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadataA);
            await ToggleResultRowAsync(metadataB);

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: download failed"));

            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();
            await ExpectErrorDialogAndDismissAsync("ErrorDialog should appear when download fails");

            var toggles = await GetResultRowTogglesAsync();

            Assert.That(toggles, Has.All.Matches<Toggle>(t => t.isOn));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickDownload_DialogStaysOpen()
        {
            var metadata = CreateSearchResultMetadata("device-1", "Found Capture");
            var spyBackend = new SpyBackend { SearchResult = new[] { metadata } };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadata);
            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            Assert.That(resultTask.Status, Is.Not.EqualTo(UniTaskStatus.Succeeded),
                "dialog should remain open after download");

            var closeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CloseButton"), interactable: true);
            Assert.That(closeResult.GameObject, Is.Not.Null);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DownloadFails_ShowsErrorDialogAndKeepsDialogOpen()
        {
            var metadata = CreateSearchResultMetadata("device-1", "Found Capture");
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { metadata },
                DownloadAsyncException = new BackendException("download failed"),
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadata);

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: download failed"));

            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            await ExpectErrorDialogAndDismissAsync("ErrorDialog should appear when download fails");

            Assert.That(resultTask.Status, Is.Not.EqualTo(UniTaskStatus.Succeeded),
                "download dialog should remain open after download fails");

            var downloadResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "DownloadButton"), interactable: true);
            Assert.That(downloadResult.GameObject, Is.Not.Null,
                "DownloadButton should be interactable again after the error dialog is dismissed");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SearchFails_ShowsErrorDialogAndKeepsDialogOpen()
        {
            var spyBackend = new SpyBackend { SearchAsyncException = new BackendException("search failed") };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: search failed"));

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            await ExpectErrorDialogAndDismissAsync("ErrorDialog should appear when search fails");

            Assert.That(resultTask.Status, Is.Not.EqualTo(UniTaskStatus.Succeeded),
                "download dialog should remain open after search fails");

            var searchResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), interactable: true);
            Assert.That(searchResult.GameObject, Is.Not.Null,
                "SearchButton should be interactable again after the error dialog is dismissed");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CommunicationInProgress_ButtonsAreNotInteractable()
        {
            var spyBackend = new SpyBackend { SearchGate = new UniTaskCompletionSource() };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var searchResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), reachable: false);
            Assert.That(searchResult.GameObject.GetComponent<Button>().interactable, Is.False,
                "SearchButton should be non-interactable while communicating");

            // teardown
            spyBackend.SearchGate!.TrySetResult();
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickClose_ReturnsClose()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("CloseButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(DownloadDialogResult.Close));
        }

        // --- Backend gating: Search/Download buttons ---

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSet_TheSearchButtonIsInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var buttonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), interactable: true);
            Assert.That(buttonResult.GameObject, Is.Not.Null, "SearchButton should be interactable");

            // teardown
            await Click("CloseButton");
        }

        [TestCase("SearchButton")]
        [TestCase("DownloadButton")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendNotSet_ActionButtonIsNotInteractable(string buttonName)
        {
            // _config.Backend is left unset (SetUp default).
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var buttonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), buttonName), reachable: false);
            Assert.That(buttonResult.GameObject.GetComponent<Button>().interactable, Is.False,
                $"'{buttonName}' should not be interactable when Config.Backend is unset");

            // teardown
            await Click("CloseButton");
        }

        [TestCase(true)]
        [TestCase(false)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheCloseButtonIsInteractable(bool hasBackend)
        {
            if (hasBackend)
            {
                _config.Backend = new SpyBackend();
            }

            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var closeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CloseButton"), interactable: true);
            Assert.That(closeResult.GameObject, Is.Not.Null, "CloseButton should be interactable");

            // teardown
            await Click("CloseButton");
        }

        [TestCase(true)]
        [TestCase(false)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheAddTagButtonIsInteractable(bool hasBackend)
        {
            if (hasBackend)
            {
                _config.Backend = new SpyBackend();
            }

            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var addButtonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), interactable: true);
            Assert.That(addButtonResult.GameObject, Is.Not.Null, "add-tag button should be interactable");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: search and download buttons rendered in a disabled (grayed-out) state; close button and add-tag button rendered in an enabled state; all buttons within the dialog background with no overlap; label/background contrast; font size, style, and family consistent across buttons; no missing glyphs (tofu/blank); no sprite distortion, bleeding, or unintended clipping")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendNotSet_RendersSearchAndDownloadButtonsAsDisabled()
        {
            // _config.Backend is left unset (SetUp default).
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CloseButton");
        }

        // --- Layout ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheDialogBackgroundIs360x410()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();

            Assert.That(bgRt.rect.width, Is.EqualTo(360f).Within(0.5f), "background width");
            Assert.That(bgRt.rect.height, Is.EqualTo(410f).Within(0.5f), "background height");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_LayoutIsCorrect()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();
            var bgRect = UiLayoutUtils.GetLocalRect(bgRt, bgRt);

            var controls = new (Type ComponentType, string Name)[]
            {
                (typeof(Text), "QueryLabel"), (typeof(InputField), "Query"),
                (typeof(Text), "DateLabel"), (typeof(InputField), "FromDate"), (typeof(InputField), "ToDate"),
                (typeof(Text), "DeviceLabel"), (typeof(Dropdown), "Device"),
                (typeof(Text), "TagLabel"), (typeof(Button), "AddTagButton"),
                (typeof(Button), "SearchButton"), (typeof(Button), "SelectAllButton"),
                (typeof(Button), "DeselectAllButton"),
                (typeof(ScrollRect), "ResultsScroll"),
                (typeof(Button), "DownloadButton"), (typeof(Button), "CloseButton"),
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
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: the query row, the date row with the empty from-date and to-date fields side by side separated by the \"-\" separator, the device row, the tag row, the search button row, the select-all/deselect-all button row, the results list area, and the bottom close/download buttons are drawn in that order; no metadata area is drawn; the disabled download button renders grayed out; text/background contrast; font size, style and family consistent across the row labels and the buttons; no missing glyphs; no sprite distortion or unintended clipping")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersTheSearchAndResultControls()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CloseButton");
        }

        // --- Tags search filter ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheTagLabelIsDisplayed()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var labelResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "TagLabel"), reachable: false);
            Assert.That(labelResult.GameObject.GetComponent<Text>().text, Is.EqualTo("tag:"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheAddTagButtonLabelIsPlusSign()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var addButtonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), interactable: true);
            Assert.That(addButtonResult.GameObject.GetComponentInChildren<Text>().text, Is.EqualTo("+"));

            // teardown
            await Click("CloseButton");
        }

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

            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("AddTagButton");
            await Awaitable.NextFrameAsync();

            // AddButton is non-interactable on open with blank input (TagRules.CanAdd), so its
            // presence -- not its interactable state -- is what proves the dialog opened.
            var addButtonResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddButton"), reachable: false);
            Assert.That(addButtonResult.GameObject, Is.Not.Null, "AddTagDialog should be displayed");

            // teardown
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagAddedFromTheAddTagDialog_TheTagIsDisplayedInTheFlow()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("regression");

            var tag = await FindTagButtonAsync("regression");
            Assert.That(tag, Is.Not.Null);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchTag_NoConfirmDialogIsShown()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("regression");
            await Click("Tag:regression");
            await Awaitable.NextFrameAsync();

            Exception? caughtEx = null;
            try
            {
                await new GameObjectFinder(0.2D).FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), "ConfirmButton"), interactable: true);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "removing a search tag should not ask for confirmation");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchTag_TheTagIsNoLongerDisplayed()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("regression");
            await Click("Tag:regression");
            await Awaitable.NextFrameAsync();

            Exception? caughtEx = null;
            try
            {
                await new GameObjectFinder(0.2D).FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), "Tag:regression"), reachable: false);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "the clicked search tag should no longer be displayed");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SearchWithTags_PassesThoseTagsToTheBackendSearch()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("regression");
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.CapturedSearchQuery?.Tags, Is.EquivalentTo(new[] { "regression" }));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SearchWithoutTags_PassesAnEmptyTagListToTheBackendSearch()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.CapturedSearchQuery?.Tags, Is.Empty);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CommunicationInProgress_TagCellsAndTheAddTagButtonAreNotInteractable()
        {
            var spyBackend = new SpyBackend { SearchGate = new UniTaskCompletionSource() };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("regression");
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var tagResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "Tag:regression"), reachable: false);
            Assert.That(tagResult.GameObject.GetComponent<Button>().interactable, Is.False,
                "tag cell should be non-interactable while communicating");
            var addButtonResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), reachable: false);
            Assert.That(addButtonResult.GameObject.GetComponent<Button>().interactable, Is.False,
                "add-tag button should be non-interactable while communicating");

            // teardown
            spyBackend.SearchGate!.TrySetResult();
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        // 8, not the pre-cap 6: the tag flow no longer grows the dialog past
        // TagFlowMetrics.Default.MaxVisibleRows (3 rows) -- it scrolls inside TagFlowScroll instead --
        // so the interesting condition is "more flow rows than the viewport shows at once". At the
        // ~165px cell width these tag names produce (two cells per 340-unit row), 8 tags wrap to
        // 4 rows plus the row holding the add button, comfortably past the 3-row cap.
        private const int OverflowingTagCount = 8;

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task MoreSearchTagsThanTheTagAreaShowsAtOnce_LayoutIsCorrect()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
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
                         (typeof(Button), "SearchButton"), (typeof(Button), "SelectAllButton"),
                         (typeof(Button), "DeselectAllButton"), (typeof(ScrollRect), "ResultsScroll"),
                         (typeof(Button), "DownloadButton"), (typeof(Button), "CloseButton"),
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
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: tag cells render inside the scrollable tag area with the \"+\" add-tag button at the end of the last tag row; once the tags exceed the visible tag rows the area scrolls instead of growing and draws a scrollbar; the controls below the tag area stay in place; tag text/background contrast; typography consistent with the other dialog controls")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task WithSearchTags_RendersTheTagFlow()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            // More tags than the tag area shows at once, so the screenshot captures the scrolling state.
            foreach (var tag in CreateManyTags(OverflowingTagCount))
            {
                await AddTagViaDialogAsync(tag);
            }

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CloseButton");
        }
    }
}
