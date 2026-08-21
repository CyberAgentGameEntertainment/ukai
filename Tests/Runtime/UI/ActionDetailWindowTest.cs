// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.IO;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.RuntimeInternals;
using Ukai.ReplayableActions;
using TestHelper.Attributes;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    public class ActionDetailWindowTest
    {
        private static readonly GameObjectFinder s_finder = new(0.1d);

        private string? _screenshotDirectory;

        [TearDown]
        public void TearDown()
        {
            if (_screenshotDirectory != null && Directory.Exists(_screenshotDirectory))
            {
                Directory.Delete(_screenshotDirectory, true);
            }
        }

        private Config CreateConfig(bool screenshotDirectoryExists)
        {
            var config = new Config { FilePath = PathHelper.CreateTemporaryFilePath("yaml") };
            _screenshotDirectory = config.ScreenshotDirectory;
            if (screenshotDirectoryExists)
            {
                Directory.CreateDirectory(_screenshotDirectory);
            }

            return config;
        }

        private static void WriteScreenshotFile(string path)
        {
            var texture = new Texture2D(2, 2);
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }

        private static async Task AssertScreenshotHiddenAsync()
        {
            TimeoutException? screenshotNotFound = null;
            try
            {
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(RawImage), name: "Screenshot"),
                    reachable: false);
            }
            catch (TimeoutException ex)
            {
                screenshotNotFound = ex;
            }

            Assert.That(screenshotNotFound, Is.Not.Null, "screenshot should be hidden");
        }

        [Test]
        [CreateScene]
        public async Task DisplayActionDetail_YamlOnly_ShowYamlOnly()
        {
            var action = new NoteAction();

            using var sut = new ActionDetailWindow(new Config());
            sut.DisplayActionDetail(action);
            await UniTask.NextFrame();

            var yamlResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"));
        }

        [Test]
        [CreateScene]
        public async Task DisplayActionDetail_WithException_ShowExceptionAndYaml()
        {
            var action = new NoteAction();
            var exception = new ApplicationException("Foo Bar");

            using var sut = new ActionDetailWindow(new Config());
            sut.DisplayActionDetail(action, exception);
            await UniTask.NextFrame();

            var errorMessageResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "ErrorMessage"),
                    reachable: false);
            Assert.That(errorMessageResult.GameObject.GetComponent<Text>().text,
                Does.StartWith("System.ApplicationException: Foo Bar"), "error message text");

            var yamlResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"), "yaml text");
        }

        [Test]
        [CreateScene]
        public async Task DisplayActionDetail_WithKnownException_ShowExceptionAndYaml()
        {
            var action = new NoteAction();
            var exception = new ApplicationException("Foo Bar");

            using var sut = new ActionDetailWindow(new Config());
            sut.DisplayActionDetail(action, exception); // Add exception to dictionary
            await UniTask.NextFrame();
            sut.Hide();
            await UniTask.NextFrame();

            sut.DisplayActionDetail(action, exception); // known exception is retrieved from dictionary
            await UniTask.NextFrame();

            var errorMessageResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "ErrorMessage"),
                    reachable: false);
            Assert.That(errorMessageResult.GameObject.GetComponent<Text>().text,
                Does.StartWith("System.ApplicationException: Foo Bar"), "error message text");

            var yamlResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"), "yaml text");
        }

        [Test]
        [CreateScene]
        public async Task DisplayActionDetail_WithoutExceptionButExistDirectory_ShowExceptionAndYaml()
        {
            var action = new NoteAction();
            var exception = new ApplicationException("Foo Bar");

            using var sut = new ActionDetailWindow(new Config());
            sut.DisplayActionDetail(action, exception); // Add exception to dictionary
            await UniTask.NextFrame();
            sut.Hide();
            await UniTask.NextFrame();

            sut.DisplayActionDetail(action); // not exception, but known exception is retrieved from dictionary
            await UniTask.NextFrame();

            var errorMessageResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "ErrorMessage"),
                    reachable: false);
            Assert.That(errorMessageResult.GameObject.GetComponent<Text>().text,
                Does.StartWith("System.ApplicationException: Foo Bar"), "error message text");

            var yamlResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"), "yaml text");
        }

        [Test]
        [CreateScene]
        public async Task DisplayActionDetail_ScreenshotFileNotFound_ShowYamlWithoutScreenshot(
            [Values] bool screenshotDirectoryExists)
        {
            var config = CreateConfig(screenshotDirectoryExists);
            var action = new NoteAction { Screenshot = "Capture_0001.png" };

            using var sut = new ActionDetailWindow(config);
            sut.DisplayActionDetail(action);
            await UniTask.NextFrame();

            await AssertScreenshotHiddenAsync();

            var yamlResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"), "yaml text");
        }

        [Test]
        [CreateScene]
        public async Task DisplayActionDetail_ScreenshotFileExists_ShowScreenshotAndYaml()
        {
            var config = CreateConfig(screenshotDirectoryExists: true);
            WriteScreenshotFile(Path.Combine(config.ScreenshotDirectory, "Capture_0001.png"));
            var action = new NoteAction { Screenshot = "Capture_0001.png" };

            using var sut = new ActionDetailWindow(config);
            sut.DisplayActionDetail(action);
            await UniTask.NextFrame();

            var screenshotResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(RawImage), name: "Screenshot"),
                    reachable: false);
            Assert.That(screenshotResult.GameObject, Is.Not.Null, "screenshot should be shown");

            var yamlResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"), "yaml text");
        }

        [Test]
        [CreateScene]
        public async Task DisplayActionDetail_ScreenshotFileNotFoundAfterScreenshotDisplayed_ShowYamlWithoutScreenshot()
        {
            var config = CreateConfig(screenshotDirectoryExists: true);
            WriteScreenshotFile(Path.Combine(config.ScreenshotDirectory, "Capture_0001.png"));
            var shownAction = new NoteAction { Screenshot = "Capture_0001.png" };
            var missingAction = new NoteAction { Screenshot = "Capture_0002.png" };

            using var sut = new ActionDetailWindow(config);
            sut.DisplayActionDetail(shownAction);
            await UniTask.NextFrame();

            sut.DisplayActionDetail(missingAction);
            await UniTask.NextFrame();

            await AssertScreenshotHiddenAsync();

            var yamlResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"), "yaml text");
        }
    }
}
