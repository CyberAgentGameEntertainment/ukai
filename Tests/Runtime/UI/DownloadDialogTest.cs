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

        private static Metadata CreateSearchResultMetadata(string deviceUniqueIdentifier, string title)
        {
            return new Metadata
            {
                Title = title,
                CaptureConditions = new InitializeAction
                {
                    DeviceUniqueIdentifier = deviceUniqueIdentifier,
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

        private static async UniTask AssertWithinDialogBackgroundAsync(Type componentType, string name,
            RectTransform bgRt, Rect bgRect)
        {
            Assert.That(UiLayoutUtils.IsWithin(await FindLocalRectAsync(componentType, name, bgRt), bgRect),
                Is.True, $"'{name}' must fit within the dialog background");
        }

        // 6, not MetadataDialogTest's 20: DownloadDialog's tag flow is uncapped (no scroll viewport),
        // so every flow row it gains grows the dialog, and what breaks first is not the 480-unit
        // canvas height but CloseButton -- the dialog is centered, so the Buttons row stays fully on
        // screen only while the background is at most 490 tall. At the ~165px cell width these tag
        // names produce, 6 tags wrap to 3 rows plus the row holding the add button, measuring 447.
        private const int WrappingTagCount = 6;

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

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearch_CallsSearchAsyncAndPopulatesResults()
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

            await TextInput("Query", "keyword");
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.WasSearchAsyncCalled, Is.True);

            var resultsResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Dropdown), "Results"));
            var resultsDropdown = resultsResult.GameObject.GetComponent<Dropdown>();
            Assert.That(resultsDropdown.options.Count, Is.EqualTo(1));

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

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task SelectResult_ShowsMetadataTextWithoutScreenshot()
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

            var resultsResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Dropdown), "Results"));
            var resultsDropdown = resultsResult.GameObject.GetComponent<Dropdown>();
            resultsDropdown.value = 0;
            await Awaitable.NextFrameAsync();

            var metadataResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Metadata"), reachable: false);
            Assert.That(metadataResult.GameObject.GetComponent<Text>().text, Does.Contain("Found Capture"));

            Exception? screenshotCaughtEx = null;
            try
            {
                await new GameObjectFinder(0.2D).FindByMatcherAsync(
                    new ComponentMatcher(typeof(RawImage), "Screenshot"), reachable: true);
            }
            catch (TimeoutException ex)
            {
                screenshotCaughtEx = ex;
            }

            Assert.That(screenshotCaughtEx, Is.Not.Null, "no screenshot should be displayed for downloaded metadata");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickDownload_CallsDownloadAsyncToDeviceDirectory()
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

            var resultsResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Dropdown), "Results"));
            var resultsDropdown = resultsResult.GameObject.GetComponent<Dropdown>();
            resultsDropdown.value = 0;
            await Awaitable.NextFrameAsync();

            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.WasDownloadAsyncCalled, Is.True);
            Assert.That(spyBackend.DownloadDestinationDirectory, Is.EqualTo(Path.Combine(_baseDirectory, "device-1")));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickDownload_DialogStaysOpen()
        {
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { CreateSearchResultMetadata("device-1", "Found Capture") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var resultsResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Dropdown), "Results"));
            var resultsDropdown = resultsResult.GameObject.GetComponent<Dropdown>();
            resultsDropdown.value = 0;
            await Awaitable.NextFrameAsync();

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
        public async Task DownloadFails_ShowsErrorDialogAndKeepsDialogOpen()
        {
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { CreateSearchResultMetadata("device-1", "Found Capture") },
                DownloadAsyncException = new BackendException("download failed"),
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var resultsResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Dropdown), "Results"));
            var resultsDropdown = resultsResult.GameObject.GetComponent<Dropdown>();
            resultsDropdown.value = 0;
            await Awaitable.NextFrameAsync();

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

        [TestCase("SearchButton")]
        [TestCase("DownloadButton")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendSet_ActionButtonIsInteractable(string buttonName)
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var buttonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), buttonName), interactable: true);
            Assert.That(buttonResult.GameObject, Is.Not.Null, $"'{buttonName}' should be interactable");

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

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_AllDialogBodyControlsAreWithinTheDialogBackground()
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

            await AssertWithinDialogBackgroundAsync(typeof(Text), "QueryLabel", bgRt, bgRect);
            await AssertWithinDialogBackgroundAsync(typeof(InputField), "Query", bgRt, bgRect);
            await AssertWithinDialogBackgroundAsync(typeof(Text), "DeviceLabel", bgRt, bgRect);
            await AssertWithinDialogBackgroundAsync(typeof(Dropdown), "Device", bgRt, bgRect);
            await AssertWithinDialogBackgroundAsync(typeof(Text), "TagLabel", bgRt, bgRect);
            await AssertWithinDialogBackgroundAsync(typeof(Button), "AddTagButton", bgRt, bgRect);
            await AssertWithinDialogBackgroundAsync(typeof(Button), "SearchButton", bgRt, bgRect);
            await AssertWithinDialogBackgroundAsync(typeof(Dropdown), "Results", bgRt, bgRect);
            await AssertWithinDialogBackgroundAsync(typeof(Text), "Metadata", bgRt, bgRect);
            await AssertWithinDialogBackgroundAsync(typeof(Button), "DownloadButton", bgRt, bgRect);
            await AssertWithinDialogBackgroundAsync(typeof(Button), "CloseButton", bgRt, bgRect);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: the `query:` label sits at the left edge of the first body row with the query input field immediately to its right; the `device:` label sits at the left edge of the second row with the device dropdown immediately to its right; the `tag:` label sits at the left edge of the tag row with the tag flow to its right; the three row labels share one left edge and their controls share another; the search button, results dropdown, and metadata area follow below; the bottom action buttons are ordered left-to-right Close, Download; label and control text is not clipped; text/background contrast; typography (font size, style, family) consistent between the three row labels and the other dialog labels, with no missing glyphs")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersSearchAndResultControls()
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
        public async Task Shown_TheTagFlowAndAddTagButtonAreVisible()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var addButtonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), interactable: true);
            Assert.That(addButtonResult.GameObject, Is.Not.Null, "add-tag button should be displayed");

            // teardown
            await Click("CloseButton");
        }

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

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagsWrapToMultipleRows_AllTagCellsAndTheControlsBelowAreWithinTheDialogBackground()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var tags = CreateManyTags(WrappingTagCount);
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

            foreach (var tag in tags)
            {
                var tagRt = (await FindTagButtonAsync(tag, interactable: false)).GetComponent<RectTransform>();
                Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(tagRt, bgRt), bgRect), Is.True,
                    $"tag cell '{tag}' must fit within the dialog background");
            }

            var addButtonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "AddTagButton"), reachable: false);
            var addButtonRt = addButtonResult.GameObject.GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(addButtonRt, bgRt), bgRect), Is.True);

            var resultsResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Dropdown), "Results"), reachable: false);
            var resultsRt = resultsResult.GameObject.GetComponent<RectTransform>();
            Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(resultsRt, bgRt), bgRect), Is.True);

            foreach (var buttonName in new[] { "SearchButton", "DownloadButton", "CloseButton" })
            {
                var buttonResult = await s_finder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), buttonName), reachable: false);
                var buttonRt = buttonResult.GameObject.GetComponent<RectTransform>();
                Assert.That(UiLayoutUtils.IsWithin(UiLayoutUtils.GetLocalRect(buttonRt, bgRt), bgRect), Is.True,
                    $"'{buttonName}' must fit within the dialog background");
            }

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task TagsWrapToMultipleRows_NoTagCellOverlapsTheControlsBelowTheTagFlow()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var tags = CreateManyTags(WrappingTagCount);
            foreach (var tag in tags)
            {
                await AddTagViaDialogAsync(tag);
            }

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var bgRt = bgResult.GameObject.GetComponent<RectTransform>();

            var flowRects = new List<(string Name, Rect Rect)>();
            foreach (var tag in tags)
            {
                var tagRt = (await FindTagButtonAsync(tag, interactable: false)).GetComponent<RectTransform>();
                flowRects.Add(($"tag cell '{tag}'", UiLayoutUtils.GetLocalRect(tagRt, bgRt)));
            }

            flowRects.Add(("add-tag button", await FindLocalRectAsync(typeof(Button), "AddTagButton", bgRt)));

            foreach (var (componentType, name) in new[]
                     {
                         (typeof(Button), "SearchButton"), (typeof(Dropdown), "Results"),
                         (typeof(Text), "Metadata"), (typeof(Button), "DownloadButton"),
                         (typeof(Button), "CloseButton"),
                     })
            {
                var belowRect = await FindLocalRectAsync(componentType, name, bgRt);
                foreach (var flow in flowRects)
                {
                    Assert.That(flow.Rect.Overlaps(belowRect), Is.False,
                        $"{flow.Name} must not overlap '{name}'");
                }
            }

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: the tag flow sits to the right of the `tag:` label on the row below the `device:` row; search tags render as link-styled text distinguishable from the plain row labels; the `+` add-tag button renders at the end of the last tag row as a compact button barely wider than its glyph, and that glyph is fully rendered, centered, and not clipped; the action buttons below stay ordered left-to-right Close, Download; tag text/background contrast; typography consistent with the other dialog controls")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task WithSearchTags_RendersTheTagFlow()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await AddTagViaDialogAsync("regression");
            await AddTagViaDialogAsync("ios");

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CloseButton");
        }
    }
}
