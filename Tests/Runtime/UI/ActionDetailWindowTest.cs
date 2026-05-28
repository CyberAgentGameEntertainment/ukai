// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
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

        [Test]
        [CreateScene]
        [TakeScreenshot]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: element positions within screen, no overlap between elements, correct visibility state, YAML text displayed without error message, text/background contrast")]
        public async Task DisplayActionDetail_YamlOnly_ShowYamlOnly()
        {
            var action = new NoteAction();

            using var sut = new ActionDetailWindow(new ReplayConfig());
            sut.DisplayActionDetail(action);
            await UniTask.NextFrame();

            var yamlResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"));
        }

        [Test]
        [CreateScene]
        [TakeScreenshot]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: element positions within screen, no overlap between elements, correct visibility state, error message and YAML text displayed correctly, text/background contrast")]
        public async Task DisplayActionDetail_WithException_ShowExceptionAndYaml()
        {
            var action = new NoteAction();
            var exception = new ApplicationException("Foo Bar");

            using var sut = new ActionDetailWindow(new ReplayConfig());
            sut.DisplayActionDetail(action, exception);
            await UniTask.NextFrame();

            var errorMessageResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "ErrorMessage"), reachable: false);
            Assert.That(errorMessageResult.GameObject.GetComponent<Text>().text, Does.StartWith("System.ApplicationException: Foo Bar"), "error message text");

            var yamlResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"), "yaml text");
        }

        [Test]
        [CreateScene]
        [TakeScreenshot]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: element positions within screen, no overlap between elements, correct visibility state, error message and YAML text displayed correctly, text/background contrast")]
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

            var errorMessageResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "ErrorMessage"), reachable: false);
            Assert.That(errorMessageResult.GameObject.GetComponent<Text>().text, Does.StartWith("System.ApplicationException: Foo Bar"), "error message text");

            var yamlResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"), "yaml text");
        }

        [Test]
        [CreateScene]
        [TakeScreenshot]
        [Category("VisualVerification")]
        [Description("Verify the screenshots from the following perspectives: element positions within screen, no overlap between elements, correct visibility state, error message and YAML text displayed correctly, text/background contrast")]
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

            var errorMessageResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "ErrorMessage"), reachable: false);
            Assert.That(errorMessageResult.GameObject.GetComponent<Text>().text, Does.StartWith("System.ApplicationException: Foo Bar"), "error message text");

            var yamlResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Text), name: "Yaml"), reachable: false);
            Assert.That(yamlResult.GameObject.GetComponent<Text>().text, Does.StartWith("!NoteAction"), "yaml text");
        }
    }
}
