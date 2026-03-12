// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using UnityEngine;
using UnityEngine.EventSystems;
using File = System.IO.File;

namespace Ukai.Components
{
    [TestFixture]
    public class ClickCapturerTest
    {
        private const string TestScene = "../../Scenes/ClickCapturerTest.unity";

        [SetUp]
        public void SetUp()
        {
            CaptureController.DisposeInstance();
            ReplayController.DisposeInstance();
            // Note: Startでインスタンスを保持しているので、テストシーンのロード直後に破棄
        }

        [Test]
        [LoadScene(TestScene)]
        public async Task OnPointerClick_Button_Captured()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);

            var gameObject = GameObject.Find("Button");
            var eventData = new PointerEventData(EventSystem.current);
            ExecuteEvents.ExecuteHierarchy(gameObject, eventData, ExecuteEvents.pointerDownHandler);

            await Task.Delay(200);

            ExecuteEvents.ExecuteHierarchy(gameObject, eventData, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(gameObject, eventData, ExecuteEvents.pointerClickHandler);

            await captureController.StopCaptureAsync();

            var actual = await File.ReadAllTextAsync(path);
            Assert.That(actual, Does.Contain("clickTarget: !ReplayableButton"));
        }

        [Test]
        [LoadScene(TestScene)]
        public async Task OnPointerClick_Image_Captured()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);

            var gameObject = GameObject.Find("Image");
            var eventData = new PointerEventData(EventSystem.current);
            ExecuteEvents.ExecuteHierarchy(gameObject, eventData, ExecuteEvents.pointerDownHandler);

            await Task.Delay(200);

            ExecuteEvents.ExecuteHierarchy(gameObject, eventData, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(gameObject, eventData, ExecuteEvents.pointerClickHandler);

            await captureController.StopCaptureAsync();

            var actual = await File.ReadAllTextAsync(path);
            Assert.That(actual, Does.Contain("clickTarget: !ReplayableObject"));
        }
    }
}
