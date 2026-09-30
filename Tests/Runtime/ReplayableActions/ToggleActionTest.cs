// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.Extensions;
using TestHelper.UI.GameObjectMatchers;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class ToggleActionTest
    {
        private static readonly GameObjectFinder s_finder = new();

        [Test]
        [SuppressMessage("ReSharper", "ConvertToConstant.Local")]
        public void ConstructorWithToggle_SetsProperties([Values] bool isOn)
        {
            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = new GameObject(parentName);

            var toggleName = "Constructor test toggle";
            var togglePath = $"/{parentName}/{toggleName}";
            var toggle = new GameObject(toggleName).AddComponent<Toggle>();
            toggle.transform.SetParent(parent.transform);
            toggle.isOn = isOn;

            var toggleText = $"{toggleName} text";
            var text = new GameObject().AddComponent<Text>();
            text.transform.SetParent(toggle.transform);
            text.text = toggleText;

            var actual = new ToggleAction(toggle);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.ToggleTarget, Is.TypeOf<ReplayableToggle>());
            Assert.That(actual.IsOn, Is.EqualTo(isOn));

            var actualToggle = (ReplayableToggle)actual.ToggleTarget;
            Assert.That(actualToggle.Name, Is.EqualTo(toggleName));
            Assert.That(actualToggle.Path, Is.EqualTo(togglePath));
            Assert.That(actualToggle.Text, Is.EqualTo(toggleText));
        }

        private static IEnumerable<TestCaseData> ReplayActionAsync_ToggleTargetFactoryCases()
        {
            yield return new TestCaseData(
                (Func<GameObject, IReplayableObject>)(go => new ReplayableToggle(
                    name: go.name,
                    path: go.transform.GetPath(),
                    text: null))
            ).SetName("WithReplayableToggle");
            yield return new TestCaseData(
                (Func<GameObject, IReplayableObject>)(go => new ReplayableObject(
                    name: go.name,
                    path: go.transform.GetPath()))
            ).SetName("WithReplayableObject");
        }

        [TestCaseSource(nameof(ReplayActionAsync_ToggleTargetFactoryCases))]
        [Category("Integration")]
        [LoadScene("../../Scenes/ToggleTest.unity")]
        public async Task ReplayActionAsync_ClickToggle(Func<GameObject, IReplayableObject> toggleTargetFactory)
        {
            var toggleResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Toggle)), reachable: false);
            var toggle = toggleResult.GameObject.GetComponent<Toggle>();
            Assume.That(toggle.isOn, Is.False);

            var sut = new ToggleAction(
                toggleTarget: toggleTargetFactory(toggle.gameObject),
                isOn: true,
                paginator: null,
                frameCount: 0,
                unscaledTime: 0f,
                screenshot: null);
            var controller = ReplayController.Instance;
            controller.SetupTools(new Config { TimeoutSeconds = 0.1f });
            await sut.ReplayActionAsync(controller);

            Assert.That(toggle.isOn, Is.True);
        }

        [Test]
        [Category("Integration")]
        [LoadScene("../../Scenes/ToggleOnScrollView.unity")]
        public async Task ReplayActionAsync_WithPaginator_ClickToggle()
        {
            var toggleResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Toggle)), reachable: false);
            var toggle = toggleResult.GameObject.GetComponent<Toggle>();
            Assume.That(toggle.isOn, Is.False);

            var scrollerResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(ScrollRect)), reachable: false);
            var scroller = scrollerResult.GameObject.GetComponent<ScrollRect>();

            var sut = new ToggleAction(
                toggleTarget: new ReplayableToggle(
                    name: toggle.gameObject.name,
                    path: toggle.gameObject.transform.GetPath(),
                    text: null),
                isOn: true,
                paginator: new ReplayableObject(
                    name: null!,
                    path: scroller.gameObject.transform.GetPath()),
                frameCount: 0,
                unscaledTime: 0f,
                screenshot: null);
            var controller = ReplayController.Instance;
            controller.SetupTools(new Config { TimeoutSeconds = 0.1f });
            await sut.ReplayActionAsync(controller);

            Assert.That(toggle.isOn, Is.True);
        }

        [TestCase(false, false, false)]
        [TestCase(false, true, true)]
        [TestCase(true, false, false)]
        [TestCase(true, true, true)]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../../Scenes/ToggleTest.unity")]
        public async Task RoundTripTest_ReproduceOperation(bool before, bool isOn, bool expected)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var toggleResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Toggle)), reachable: false);
            var toggle = toggleResult.GameObject.GetComponent<Toggle>();
            toggle.isOn = isOn;
            var action = new ToggleAction(toggle);

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Reset
            toggle.isOn = before;
            await Awaitable.NextFrameAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            Assert.That(toggle.isOn, Is.EqualTo(expected));
        }

        [Test]
        [LoadScene("../../Scenes/ToggleOnScrollView.unity")]
        public async Task ConstructorWithToggle_ToggleInsideScrollRect_PaginatorIsScrollViewObject()
        {
            var result =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Toggle)), reachable: false);
            var toggle = result.GameObject.GetComponent<Toggle>();

            var actual = new ToggleAction(toggle);

            Assert.That(actual.Paginator, Is.Not.Null);
            Assert.That(actual.Paginator!.Name, Is.EqualTo("Scroll View"));
        }
    }
}
