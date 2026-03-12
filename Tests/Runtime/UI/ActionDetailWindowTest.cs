// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions;
using TestHelper.Attributes;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    public class ActionDetailWindowTest
    {
        private static Text FindYaml()
        {
            return GameObject.FindObjectsByType<Text>(FindObjectsSortMode.None)
                .First(x => x.name == "Yaml");
        }

        private static Text FindErrorMessage()
        {
            return GameObject.FindObjectsByType<Text>(FindObjectsSortMode.None)
                .First(x => x.name == "ErrorMessage");
        }

        [Test]
        [CreateScene]
        [TakeScreenshot]
        public async Task DisplayActionDetail_YamlOnly_ShowYamlOnly()
        {
            var action = new NoteAction();

            using var sut = new ActionDetailWindow(new ReplayConfig());
            sut.DisplayActionDetail(action);
            await UniTask.NextFrame();

            var yaml = FindYaml();
            Assert.That(yaml.text, Does.StartWith("!NoteAction"));
        }

        [Test]
        [CreateScene]
        [TakeScreenshot]
        public async Task DisplayActionDetail_WithException_ShowExceptionAndYaml()
        {
            var action = new NoteAction();
            var exception = new ApplicationException("Foo Bar");

            using var sut = new ActionDetailWindow(new ReplayConfig());
            sut.DisplayActionDetail(action, exception);
            await UniTask.NextFrame();

            var errorMessage = FindErrorMessage();
            Assert.That(errorMessage.text, Does.StartWith("System.ApplicationException: Foo Bar"));

            var yaml = FindYaml();
            Assert.That(yaml.text, Does.StartWith("!NoteAction"));
        }

        [Test]
        [CreateScene]
        [TakeScreenshot]
        public async Task DisplayActionDetail_WithKnownException_ShowExceptionAndYaml()
        {
            var action = new NoteAction();
            var exception = new ApplicationException("Foo Bar");

            using var sut = new ActionDetailWindow(new ReplayConfig());
            sut.DisplayActionDetail(action, exception); // Add exception to dictionary
            await UniTask.NextFrame();
            sut.Hide();
            await UniTask.NextFrame();

            sut.DisplayActionDetail(action, exception); // known exception is retrieved from dictionary
            await UniTask.NextFrame();

            var errorMessage = FindErrorMessage();
            Assert.That(errorMessage.text, Does.StartWith("System.ApplicationException: Foo Bar"));

            var yaml = FindYaml();
            Assert.That(yaml.text, Does.StartWith("!NoteAction"));
        }

        [Test]
        [CreateScene]
        [TakeScreenshot]
        public async Task DisplayActionDetail_WithoutExceptionButExistDirectory_ShowExceptionAndYaml()
        {
            var action = new NoteAction();
            var exception = new ApplicationException("Foo Bar");

            using var sut = new ActionDetailWindow(new ReplayConfig());
            sut.DisplayActionDetail(action, exception); // Add exception to dictionary
            await UniTask.NextFrame();
            sut.Hide();
            await UniTask.NextFrame();

            sut.DisplayActionDetail(action); // not exception, but known exception is retrieved from dictionary
            await UniTask.NextFrame();

            var errorMessage = FindErrorMessage();
            Assert.That(errorMessage.text, Does.StartWith("System.ApplicationException: Foo Bar"));

            var yaml = FindYaml();
            Assert.That(yaml.text, Does.StartWith("!NoteAction"));
        }
    }
}
