// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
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
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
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
        private DownloadDialog _sut;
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
            _config = new Config();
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
        public async Task FetchDeviceNameMapFails_LogsErrorAndFallsBackToLocalTsv()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DeviceNameMap.DefaultPath)!);
            File.WriteAllText(DeviceNameMap.DefaultPath, "existing-device\tExisting Name\n");
            var spyBackend = new SpyBackend { FetchDeviceNameMapAsyncException = new BackendException("fetch failed") };
            _config.Backend = spyBackend;
            _sut?.Dispose();
            _sut = new DownloadDialog(_config);

            LogAssert.Expect(LogType.Exception, new Regex("BackendException: fetch failed"));

            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            var errorResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            Assert.That(errorResult.GameObject, Is.Not.Null, "ErrorDialog should appear when fetching device names fails");

            await Click("OkButton");
            await Awaitable.NextFrameAsync();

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

            Exception screenshotCaughtEx = null;
            try
            {
                await new GameObjectFinder(0.2D).FindByMatcherAsync(new ComponentMatcher(typeof(RawImage), "Screenshot"), reachable: true);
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

            Assert.That(resultTask.Status, Is.Not.EqualTo(UniTaskStatus.Succeeded), "dialog should remain open after download");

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

            var errorResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            Assert.That(errorResult.GameObject, Is.Not.Null, "ErrorDialog should appear when search fails");

            await Click("OkButton");
            await Awaitable.NextFrameAsync();

            Assert.That(resultTask.Status, Is.Not.EqualTo(UniTaskStatus.Succeeded), "download dialog should remain open after search fails");

            var searchResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "SearchButton"), interactable: true);
            Assert.That(searchResult.GameObject, Is.Not.Null, "SearchButton should be interactable again after the error dialog is dismissed");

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

            var errorResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            Assert.That(errorResult.GameObject, Is.Not.Null, "ErrorDialog should appear when download fails");

            await Click("OkButton");
            await Awaitable.NextFrameAsync();

            Assert.That(resultTask.Status, Is.Not.EqualTo(UniTaskStatus.Succeeded), "download dialog should remain open after download fails");

            var downloadResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "DownloadButton"), interactable: true);
            Assert.That(downloadResult.GameObject, Is.Not.Null, "DownloadButton should be interactable again after the error dialog is dismissed");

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

        [Test]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: device dropdown, query input, search button, results dropdown, and metadata area visible within the dialog, no overlap between elements, text / background contrast")]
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
    }
}
