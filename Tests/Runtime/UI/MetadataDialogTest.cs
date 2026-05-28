using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.Datastore;
using TestHelper.Attributes;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    public sealed class MetadataDialogTest : IDisposable
    {
        private static readonly GameObjectFinder Finder = new(0.1D);
        private Metadata _metadata;
        private CaptureConfig _config;
        private bool _spyUploadCaptureDataAsyncCalled;
        private MetadataDialog _sut;

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            _metadata = new Metadata();
            _config = new CaptureConfig();
#pragma warning disable CS1998
            _config.UploadCaptureDataAsync = async (_) => _spyUploadCaptureDataAsyncCalled = true;
#pragma warning restore CS1998
            _spyUploadCaptureDataAsyncCalled = false;
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);
        }

        [TearDown]
        public void TearDown() => Dispose();

        public void Dispose()
        {
            _sut?.Dispose();
            _sut = null;
            UkaiCanvas.DisposeInstance();
        }

        private static async UniTask Click(string name)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: name);
            var finderResult = await Finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);
        }

        private static async UniTask TextInput(string name, string value)
        {
            var matcher = new ComponentMatcher(componentType: typeof(InputField), name: name);
            var finderResult = await Finder.FindByMatcherAsync(matcher);
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var inputOperator = new UguiTextInputOperator();
            await inputOperator.OperateAsync(finderResult.GameObject, value, CancellationToken.None);
        }

        private static async UniTask Toggle(string name, bool isOn)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Toggle), name: name);
            var finderResult = await Finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null);

            var toggleOperator = new UguiToggleOperator();
            await toggleOperator.OperateAsync(finderResult.GameObject, isOn, finderResult.RaycastResult,
                CancellationToken.None);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_WithoutUploadFunction_DisabledUploadButton()
        {
            _config.UploadCaptureDataAsync = null;
            _sut?.Dispose();
            _sut = new MetadataDialog(_metadata, _config);

            var task = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            var matcher = new ComponentMatcher(componentType: typeof(Button), name: "UploadButton");
            var finderResult = await Finder.FindByMatcherAsync(matcher);
            var selectable = finderResult.GameObject.GetComponent<Selectable>();
            Assert.That(selectable.interactable, Is.False);

            // teardown
            await Click("CloseButton");
            await task;
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickUploadButton_CallUploadCaptureDataAsync()
        {
            var task = _sut.ShowDialogAsync();
            await Click("UploadButton");
            await task;

            Assert.That(_spyUploadCaptureDataAsyncCalled, Is.True);
        }

        [TestCase("CloseButton", true)]
        [TestCase("UploadButton", false)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickAnyButton_SetValues(string buttonName, bool runAsAutomatedTest)
        {
            const string expectedTitle = "My Capture";
            const string expectedDescription = "This is a test capture.";
            const string expectedExpected = "No issues expected.";

            var task = _sut.ShowDialogAsync();
            await TextInput("Title", expectedTitle);
            await TextInput("Description", expectedDescription);
            await TextInput("Expected", expectedExpected);
            await Toggle("RunAsAutomatedTest", runAsAutomatedTest);
            await Click(buttonName);
            await task;

            Assert.That(_metadata.Title, Is.EqualTo(expectedTitle));
            Assert.That(_metadata.Description, Is.EqualTo(expectedDescription));
            Assert.That(_metadata.Expected, Is.EqualTo(expectedExpected));
            Assert.That(_metadata.RunAsAutomatedTest, Is.EqualTo(runAsAutomatedTest));
        }
    }
}