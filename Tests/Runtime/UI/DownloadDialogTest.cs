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
            {
                // isolate from the process-wide Shared instances
                TagCandidates = new TagCandidateCache(),
                DeviceNames = new DeviceNameMapCache(),
            };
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
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_FetchesTheDeviceNameMapFromTheBackend()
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

            Assert.That(spyBackend.WasFetchDeviceNameMapAsyncCalled, Is.True, "backend fetch called");
            // The fetched map must land in the injected Config.DeviceNames cache (readable without a
            // backend) -- that sharing is what spares the other dialogs their own round trips.
            Assert.That(await _config.DeviceNames.GetAsync(null), Is.EqualTo(spyBackend.DeviceNameMapResult),
                "cache holds the fetched map");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShownASecondTime_FetchesTheDeviceNameMapFromTheBackendOnlyOnce()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-1", "Alice") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            var firstResultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
            await firstResultTask;

            _sut.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.FetchDeviceNameMapAsyncCallCount, Is.EqualTo(1));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeviceNameMapFetchFails_NoErrorDialogIsShown()
        {
            var spyBackend = new SpyBackend { FetchDeviceNameMapAsyncException = new BackendException("fetch failed") };
            _config.Backend = spyBackend;
            // SpyLogger keeps the cache's fetch-failure log out of Unity's log handler, which would
            // otherwise fail this test as an unexpected exception log.
            _config.DeviceNames = new DeviceNameMapCache(new SpyLogger());
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            TimeoutException? caughtEx = null;
            try
            {
                await new GameObjectFinder(0.5D).FindByMatcherAsync(
                    new ComponentMatcher(typeof(Button), "OkButton"), reachable: false);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null,
                "no ErrorDialog should appear when the device-name-map fetch fails");
            Assert.That(resultTask.Status, Is.Not.EqualTo(UniTaskStatus.Succeeded), "the dialog stays open");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchAfterAFailedDeviceNameMapFetch_TheResultRowsSecondaryLabelsAreEmpty()
        {
            var metadataA = CreateSearchResultMetadata("device-1", "Alpha Capture", "Stale Alpha");
            var metadataB = CreateSearchResultMetadata("device-2", "Beta Capture", "Stale Beta");
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { metadataA, metadataB },
                FetchDeviceNameMapAsyncException = new BackendException("fetch failed"),
            };
            _config.Backend = spyBackend;
            // SpyLogger keeps the cache's fetch-failure log out of Unity's log handler, which would
            // otherwise fail this test as an unexpected exception log.
            _config.DeviceNames = new DeviceNameMapCache(new SpyLogger());
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "query");
            await Awaitable.NextFrameAsync();
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var rowA = await FindResultRowAsync(metadataA);
            var rowB = await FindResultRowAsync(metadataB);

            Assert.That(GetRowTexts(rowA).DeviceName, Is.Empty, "first row device name");
            Assert.That(GetRowTexts(rowB).DeviceName, Is.Empty, "second row device name");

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
        public async Task ClickSearch_EachResultRowShowsTheTitleAndTheMappedDeviceName()
        {
            // The device name frozen into the capture's YAML ("Stale ...") must not be displayed;
            // the secondary label comes from the device-name map keyed by the device unique identifier.
            var metadataA = CreateSearchResultMetadata("device-1", "Alpha Capture", "Stale Alpha");
            var metadataB = CreateSearchResultMetadata("device-2", "Beta Capture", "Stale Beta");
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { metadataA, metadataB },
                DeviceNameMapResult = new[] { ("device-1", "Alice"), ("device-2", "Bob") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "query");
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
            Assert.That(deviceNameA, Is.EqualTo("Alice"), "first row device name");
            Assert.That(titleB, Is.EqualTo("Beta Capture"), "second row title");
            Assert.That(deviceNameB, Is.EqualTo("Bob"), "second row device name");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearch_AResultsDeviceIsNotInTheDeviceNameMap_ThatRowsSecondaryLabelIsEmpty()
        {
            var metadata = CreateSearchResultMetadata("unmapped-device", "Found Capture", "Stale Name");
            var spyBackend = new SpyBackend
            {
                SearchResult = new[] { metadata },
                DeviceNameMapResult = new[] { ("device-1", "Alice") },
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "query");
            await Awaitable.NextFrameAsync();
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var row = await FindResultRowAsync(metadata);

            Assert.That(GetRowTexts(row).DeviceName, Is.Empty);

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

            await TextInput("Query", "query");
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

            await TextInput("Query", "query");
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

            await TextInput("Query", "query");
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

            await TextInput("Query", "query");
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

            await TextInput("Query", "query");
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

            await TextInput("Query", "query");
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

            await TextInput("Query", "query");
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

            await TextInput("Query", "query");
            await Awaitable.NextFrameAsync();
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadata);
            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.DownloadCalls, Has.Count.EqualTo(1), "download call count");

            var deviceDirectory = Path.Combine(_baseDirectory, "device-1");
            var expectedFileName = metadata.CaptureConditions.CaptureDateTime.ToString(Config.CaptureTimestampFormat);
            Assert.That(File.Exists(Path.Combine(deviceDirectory, expectedFileName + ".yaml")), Is.True,
                "capture yaml should be saved under the capture's device directory");
            Assert.That(File.Exists(Path.Combine(deviceDirectory, expectedFileName + ".meta")), Is.True,
                "metadata should be saved under the capture's device directory");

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

            await TextInput("Query", "query");
            await Awaitable.NextFrameAsync();
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadataA);
            await ToggleResultRowAsync(metadataB);
            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.DownloadCalls,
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

            await TextInput("Query", "query");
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

            Assert.That(spyBackend.DownloadCalls, Is.EqualTo(new[] { metadataA }));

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
                FetchCaptureDataAsyncException = new BackendException("download failed"),
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "query");
            await Awaitable.NextFrameAsync();
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadataA);
            await ToggleResultRowAsync(metadataB);

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: download failed"));

            await Click("DownloadButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.DownloadCalls, Is.EqualTo(new[] { metadataA }));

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
                FetchCaptureDataAsyncException = new BackendException("download failed"),
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "query");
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

            await TextInput("Query", "query");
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
                FetchCaptureDataAsyncException = new BackendException("download failed"),
            };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "query");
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

            await TextInput("Query", "query");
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

            await TextInput("Query", "query");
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
        public async Task BackendSetAndQueryEntered_TheSearchButtonIsInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "query");
            await Awaitable.NextFrameAsync();

            var buttonResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), interactable: true);
            Assert.That(buttonResult.GameObject, Is.Not.Null, "SearchButton should be interactable");

            // teardown
            await Click("CloseButton");
        }

        // --- Search button gating: blank query and unparseable dates (R1/R2) ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheSearchButtonIsNotInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var searchResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), reachable: false);
            Assert.That(searchResult.GameObject.GetComponent<Button>().interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task WhitespaceOnlyQueryEntered_TheSearchButtonIsNotInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "   ");
            await Awaitable.NextFrameAsync();

            var searchResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), reachable: false);
            Assert.That(searchResult.GameObject.GetComponent<Button>().interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task QueryClearedAfterEnteringText_TheSearchButtonIsNotInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "login");
            await TextInput("Query", "");
            await Awaitable.NextFrameAsync();

            var searchResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), reachable: false);
            Assert.That(searchResult.GameObject.GetComponent<Button>().interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task QueryWithAnUnparseableDateValueEntered_TheSearchButtonIsNotInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "from:2026-01-02");
            await Awaitable.NextFrameAsync();

            var searchResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), reachable: false);
            Assert.That(searchResult.GameObject.GetComponent<Button>().interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task QueryWithAnEmptyDateTokenValueEntered_TheSearchButtonIsInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "from: login");
            await Awaitable.NextFrameAsync();

            var searchResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), interactable: true);
            Assert.That(searchResult.GameObject, Is.Not.Null);

            // teardown
            await Click("CloseButton");
        }

        // --- Search-time default date range and shorthand completion (R3/R5) ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchWithNoDateBoundsInTheQuery_SearchesWithTodayAsBothBounds()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "login");
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var today = DateTime.Today;
            Assert.That(spyBackend.CapturedSearchQuery, Is.Not.Null);
            Assert.That(spyBackend.CapturedSearchQuery!.From, Is.EqualTo(today), "From");
            Assert.That(spyBackend.CapturedSearchQuery.To, Is.EqualTo(today), "To");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            ClickSearchWithNoDateBoundsInTheQuery_TheQueryInputShowsTodayAsBothBoundsFollowedByTheFreeText()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "login");
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var today = DateTime.Today.ToString(DateRangeRules.Format);
            var queryField = await FindInputFieldAsync("Query");
            Assert.That(queryField.text, Is.EqualTo($"from:{today} to:{today} login"));

            // teardown
            await Click("CloseButton");
        }

        [TestCase("login to:2026/01/03")]
        [TestCase("from:2026/01/02 login")]
        [TestCase("from:8/5 login")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchWithADateBoundInTheQuery_TheQueryInputTextIsUnchanged(string query)
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", query);
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var queryField = await FindInputFieldAsync("Query");
            Assert.That(queryField.text, Is.EqualTo(query));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearchWithAShorthandDateInTheQuery_SearchesWithTheCompletedDate()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "from:8/5 login");
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            Assert.That(spyBackend.CapturedSearchQuery, Is.Not.Null);
            Assert.That(spyBackend.CapturedSearchQuery!.From, Is.EqualTo(new DateTime(DateTime.Today.Year, 8, 5)));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            ClickSearchWithNoDateBoundsAndQuotedFreeTextInTheQuery_TheQueryInputShowsTheWholeFreeTextInOnePairOfQuotes()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "hello world");
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            var today = DateTime.Today.ToString(DateRangeRules.Format);
            var queryField = await FindInputFieldAsync("Query");
            Assert.That(queryField.text, Is.EqualTo($"from:{today} to:{today} \"hello world\""));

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

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: search and download buttons rendered in a disabled (grayed-out) state; close button and conditions button rendered in an enabled state; all buttons within the dialog background with no overlap; label/background contrast; font size, style, and family consistent across buttons; no missing glyphs (tofu/blank); no sprite distortion, bleeding, or unintended clipping")]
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
                (typeof(InputField), "Query"), (typeof(Button), "ConditionsButton"),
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
            "After running this test, verify the screenshots from the following perspectives: the rows are drawn in the order query row (full-width input, no leading label), conditions/search button row with \"Conditions\" on the left and \"Search\" on the right, select-all/deselect-all row, results list, bottom close/download row; the results list extends from the select-all row down to the bottom button row; no date row, device row or tag row is drawn; the disabled download button renders grayed out; text/background contrast; font size, style and family consistent across labels and buttons; no missing glyphs; no sprite distortion or unintended clipping")]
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

        // --- Conditions dialog entry point ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheRemovedSearchConditionControlsAreNotInTheDialog()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var bgResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Image), "DialogBackground"), reachable: false);
            var background = bgResult.GameObject;

            Assert.That(background.GetComponentsInChildren<InputField>(true),
                Has.None.Matches<InputField>(f => f.name is "FromDate" or "ToDate"), "date fields");
            Assert.That(background.GetComponentsInChildren<Dropdown>(true),
                Has.None.Matches<Dropdown>(d => d.name == "Device"), "Device dropdown");
            Assert.That(background.GetComponentsInChildren<RectTransform>(true),
                Has.None.Matches<RectTransform>(t => t.name == "TagFlow"), "tag flow");
            Assert.That(background.GetComponentsInChildren<Button>(true),
                Has.None.Matches<Button>(b => b.name == "AddTagButton"), "add-tag button");
            Assert.That(background.GetComponentsInChildren<Text>(true),
                Has.None.Matches<Text>(t => t.name == "QueryLabel"), "query label");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheQueryInputIs350Wide()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await Awaitable.NextFrameAsync();

            var queryField = await FindInputFieldAsync("Query");
            Assert.That(queryField.GetComponent<RectTransform>().rect.width, Is.EqualTo(350f).Within(0.5f));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_TheConditionsButtonLabelReadsConditions()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var conditionsButton = await FindButtonAsync("ConditionsButton");
            Assert.That(conditionsButton.GetComponentInChildren<Text>().text, Is.EqualTo("Conditions"));

            // teardown
            await Click("CloseButton");
        }

        [TestCase(true)]
        [TestCase(false)]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickConditionsButton_ShowsTheConditionsDialog(bool hasBackend)
        {
            if (hasBackend)
            {
                _config.Backend = new SpyBackend();
            }

            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();

            // OkButton is unique to ConditionsDialog once the conditions/search date fields moved out
            // of DownloadDialog, so its presence -- not its interactable state -- proves the dialog opened.
            var okButtonResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), reachable: false);
            Assert.That(okButtonResult.GameObject, Is.Not.Null, "ConditionsDialog should be displayed");

            // teardown
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task BackendNotSet_TheConditionsButtonIsInteractable()
        {
            // _config.Backend is left unset (SetUp default).
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var conditionsResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "ConditionsButton"), interactable: true);
            Assert.That(conditionsResult.GameObject, Is.Not.Null, "ConditionsButton should be interactable");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsDialogOpened_TheDeviceDropdownShowsAllPlusTheFetchedDeviceNames()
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

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();

            var deviceDropdown = (await s_finder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Dropdown), "Device"), reachable: false)).GameObject
                .GetComponent<Dropdown>();
            Assert.That(deviceDropdown.options.Select(o => o.text), Is.EqualTo(new[] { "All", "Alice", "Bob" }));

            // teardown
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsDialogOpen_TheDownloadDialogButtonsAreNotInteractable()
        {
            var metadata = CreateSearchResultMetadata("device-1", "Found Capture");
            var spyBackend = new SpyBackend { SearchResult = new[] { metadata } };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            // Query text keeps this test exercising the modal (Conditions-open) gate rather than R1's
            // blank-query gate, which would otherwise also leave SearchButton non-interactable here.
            await TextInput("Query", "query");
            await Awaitable.NextFrameAsync();
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();
            await ToggleResultRowAsync(metadata);
            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();

            Assert.That((await FindButtonAsync("SearchButton")).interactable, Is.False, "SearchButton");
            Assert.That((await FindButtonAsync("ConditionsButton")).interactable, Is.False, "ConditionsButton");
            Assert.That((await FindButtonAsync("SelectAllButton")).interactable, Is.False, "SelectAllButton");
            Assert.That((await FindButtonAsync("DeselectAllButton")).interactable, Is.False, "DeselectAllButton");
            Assert.That((await FindButtonAsync("DownloadButton")).interactable, Is.False, "DownloadButton");
            Assert.That((await FindButtonAsync("CloseButton")).interactable, Is.False, "CloseButton");

            // teardown
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task
            ConditionsDialogOpenedForTheFirstTime_TheDateFieldsShowTodayAndTheOtherConditionFieldsAreEmpty()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var toField = await FindInputFieldAsync("ToDate");
            var deviceDropdown = (await s_finder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Dropdown), "Device"), reachable: false)).GameObject
                .GetComponent<Dropdown>();
            // TagFlow is unique to ConditionsDialog now, so its own children are the only tag cells
            // that can exist while the dialog is open.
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
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsApplied_TheQueryInputShowsThoseConditionsAsSearchSyntax()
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

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "2026/01/02");
            await TextInput("ToDate", "2026/01/03");
            var deviceDropdown = (await s_finder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Dropdown), "Device"), reachable: false)).GameObject
                .GetComponent<Dropdown>();
            deviceDropdown.value = 1; // "Alice"
            await Awaitable.NextFrameAsync();
            await AddTagViaDialogAsync("regression");
            await Click("OkButton");
            await Awaitable.NextFrameAsync();

            var queryField = await FindInputFieldAsync("Query");
            Assert.That(queryField.text, Is.EqualTo("from:2026/01/02 to:2026/01/03 device:device-1 tag:regression"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsAppliedWhileTheQueryInputAlreadyHasText_TheQueryInputShowsOnlyTheAppliedConditions()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "leftover text");
            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "2026/01/02");
            await Click("OkButton");
            await Awaitable.NextFrameAsync();

            // ToDate auto-fills to today on open (R4), and only From is edited here, so the applied
            // conditions carry today as the upper bound too.
            var today = DateTime.Today.ToString(DateRangeRules.Format);
            var queryField = await FindInputFieldAsync("Query");
            Assert.That(queryField.text, Is.EqualTo($"from:2026/01/02 to:{today}"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsDialogReopenedAfterApplying_TheFieldsShowTheAppliedConditions()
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

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "2026/01/02");
            await TextInput("ToDate", "2026/01/03");
            var deviceDropdown = (await s_finder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Dropdown), "Device"), reachable: false)).GameObject
                .GetComponent<Dropdown>();
            deviceDropdown.value = 1; // "Alice"
            await Awaitable.NextFrameAsync();
            await AddTagViaDialogAsync("regression");
            await Click("OkButton");
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var toField = await FindInputFieldAsync("ToDate");
            var reopenedDeviceDropdown = (await s_finder.FindByMatcherAsync(
                    new ComponentMatcher(typeof(Dropdown), "Device"), reachable: false)).GameObject
                .GetComponent<Dropdown>();
            var tag = await FindTagButtonAsync("regression");

            Assert.That(fromField.text, Is.EqualTo("2026/01/02"), "from-date field");
            Assert.That(toField.text, Is.EqualTo("2026/01/03"), "to-date field");
            Assert.That(reopenedDeviceDropdown.options[reopenedDeviceDropdown.value].text, Is.EqualTo("Alice"),
                "device selection");
            Assert.That(tag, Is.Not.Null, "tag cell");

            // teardown
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsCancelled_TheQueryInputTextIsUnchanged()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "keep me");
            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "2026/01/02");
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();

            var queryField = await FindInputFieldAsync("Query");
            Assert.That(queryField.text, Is.EqualTo("keep me"));

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsDialogReopenedAfterCancelling_TheFieldsShowTheLastAppliedConditions()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "2026/01/02");
            await Click("OkButton");
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "2026/09/09"); // edited, then discarded via Cancel
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            Assert.That(fromField.text, Is.EqualTo("2026/01/02"));

            // teardown
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsDialogReopenedAfterApplyingWithClearedDateFields_TheDateFieldsShowToday()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "");
            await TextInput("ToDate", "");
            await Click("OkButton");
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();

            var fromField = await FindInputFieldAsync("FromDate");
            var toField = await FindInputFieldAsync("ToDate");
            var today = DateTime.Today.ToString(DateRangeRules.Format);
            Assert.That(fromField.text, Is.EqualTo(today), "from-date field");
            Assert.That(toField.text, Is.EqualTo(today), "to-date field");

            // teardown
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsAppliedWithTheDefaultDateFields_TheSearchButtonIsInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();
            await Click("OkButton"); // no edits: the default (today-filled) date fields apply as-is
            await Awaitable.NextFrameAsync();

            var searchResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), interactable: true);
            Assert.That(searchResult.GameObject, Is.Not.Null);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsAppliedAfterClearingTheDateFields_TheSearchButtonIsNotInteractable()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();
            await TextInput("FromDate", "");
            await TextInput("ToDate", "");
            await Click("OkButton");
            await Awaitable.NextFrameAsync();

            var searchResult = await new GameObjectFinder(0.2D).FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), reachable: false);
            Assert.That(searchResult.GameObject.GetComponent<Button>().interactable, Is.False);

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ClickSearch_PassesTheParsedQueryInputToTheBackendSearch()
        {
            var spyBackend = new SpyBackend();
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await TextInput("Query", "from:2026/01/02 tag:regression keyword");
            await Click("SearchButton");
            await Awaitable.NextFrameAsync();

            // IBackend.SearchAsync now takes SearchQuery directly; the search-syntax parsing itself is
            // SearchQueryTest's responsibility, so this only asserts the parsed criteria arrived intact.
            var capturedQuery = spyBackend.CapturedSearchQuery;
            Assert.That(capturedQuery, Is.Not.Null);
            Assert.That(capturedQuery!.From, Is.EqualTo(new DateTime(2026, 1, 2)), "from");
            Assert.That(capturedQuery.Tags, Is.EqualTo(new[] { "regression" }), "tags");
            Assert.That(capturedQuery.Text, Is.EqualTo("keyword"), "free text");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: the conditions dialog is drawn fully on screen above the download dialog, the download dialog behind it is dimmed by the scrim and its controls render as disabled, no element of the two dialogs is clipped, text/background contrast and typography consistent between the two dialogs")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ConditionsDialogOpen_RendersTheConditionsDialogOverTheDownloadDialog()
        {
            _config.Backend = new SpyBackend();
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("ConditionsButton");
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("CloseButton");
        }
    }
}
