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
using Ukai.TestDoubles;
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
    public class ClickActionTest
    {
        private static readonly GameObjectFinder s_finder = new();

        [Test]
        [SuppressMessage("ReSharper", "ConvertToConstant.Local")]
        public void ConstructorWithButton_SetsProperties()
        {
            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = new GameObject(parentName);

            var buttonName = "Constructor test button";
            var buttonPath = $"/{parentName}/{buttonName}";
            var button = new GameObject(buttonName).AddComponent<Button>();
            button.transform.SetParent(parent.transform);

            var buttonText = $"{buttonName} text";
            var text = new GameObject().AddComponent<Text>();
            text.transform.SetParent(button.transform);
            text.text = buttonText;

            var buttonTexture = "btn.png";
            var image = button.gameObject.AddComponent<Image>();
            image.sprite = Sprite.Create(new Texture2D(4, 4), new Rect(Vector2.zero, new Vector2(4, 4)), Vector2.zero);
            image.sprite.name = buttonTexture;

            var clickPosition = new Vector2(100, 60);

            var actual = new ClickAction(button, clickPosition);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.ClickTarget, Is.TypeOf<ReplayableButton>());
            Assert.That(actual.ClickPosition, Is.EqualTo(clickPosition));

            var actualButton = (ReplayableButton)actual.ClickTarget;
            Assert.That(actualButton.Name, Is.EqualTo(buttonName));
            Assert.That(actualButton.Path, Is.EqualTo(buttonPath));
            Assert.That(actualButton.Text, Is.EqualTo(buttonText));
            Assert.That(actualButton.Texture, Is.EqualTo(buttonTexture));
        }

        [Test]
        [SuppressMessage("ReSharper", "ConvertToConstant.Local")]
        public void ConstructorWithGameObject_SetsProperties()
        {
            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = new GameObject(parentName);

            var gameObjectName = "Constructor test object";
            var gameObjectPath = $"/{parentName}/{gameObjectName}";
            var gameObject = new GameObject(gameObjectName);
            gameObject.transform.SetParent(parent.transform);

            var clickPosition = new Vector2(100, 60);

            var actual = new ClickAction(gameObject, clickPosition);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.ClickTarget, Is.TypeOf<ReplayableObject>());
            Assert.That(actual.ClickTarget.Name, Is.EqualTo(gameObjectName));
            Assert.That(actual.ClickTarget.Path, Is.EqualTo(gameObjectPath));
            Assert.That(actual.ClickPosition, Is.EqualTo(clickPosition));
        }

        private static IEnumerable<TestCaseData> ReplayActionAsync_ClickTargetFactoryCases()
        {
            yield return new TestCaseData(
                (Func<GameObject, IReplayableObject>)(go => new ReplayableButton(
                    name: go.name,
                    path: go.transform.GetPath(),
                    text: null,
                    texture: null))
            ).SetName("WithReplayableButton");
            yield return new TestCaseData(
                (Func<GameObject, IReplayableObject>)(go => new ReplayableObject(
                    name: go.name,
                    path: go.transform.GetPath()))
            ).SetName("WithReplayableObject");
        }

        [TestCaseSource(nameof(ReplayActionAsync_ClickTargetFactoryCases))]
        [Category("Integration")]
        [LoadScene("../../Scenes/ButtonTest.unity")]
        public async Task ReplayActionAsync_ClickCapturedButton(Func<GameObject, IReplayableObject> clickTargetFactory)
        {
            var buttonResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var button = buttonResult.GameObject.GetComponent<SpyButton>();
            Assume.That(button.WasClicked, Is.False);

            var sut = new ClickAction(
                clickTarget: clickTargetFactory(button.gameObject),
                clickPosition: Vector2.zero, // raycast position is used
                notes: null,
                paginator: null,
                frameCount: 0,
                unscaledTime: 0f,
                screenshot: null);
            var controller = ReplayController.Instance;
            controller.SetupTools(new Config { TimeoutSeconds = 0.1f });
            await sut.ReplayActionAsync(controller);

            Assert.That(button.WasClicked, Is.True);
        }

        [Test]
        [Category("Integration")]
        [LoadScene("../../Scenes/ButtonOnScrollView.unity")]
        public async Task ReplayActionAsync_WithPaginator_ClickCapturedButton()
        {
            var buttonResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var button = buttonResult.GameObject.GetComponent<SpyButton>();
            Assume.That(button.WasClicked, Is.False);

            var scrollerResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(ScrollRect)), reachable: false);
            var scroller = scrollerResult.GameObject.GetComponent<ScrollRect>();

            var sut = new ClickAction(
                clickTarget: new ReplayableButton(
                    name: button.gameObject.name,
                    path: button.gameObject.transform.GetPath(),
                    text: null,
                    texture: null),
                clickPosition: new Vector2(2f, 3f), // paginator is used, so raycast position is used
                notes: null,
                paginator: new ReplayableObject(
                    name: null!,
                    path: scroller.gameObject.transform.GetPath()),
                frameCount: 0,
                unscaledTime: 0f,
                screenshot: null);
            var controller = ReplayController.Instance;
            controller.SetupTools(new Config { TimeoutSeconds = 0.1f });
            await sut.ReplayActionAsync(controller);

            Assert.That(button.WasClicked, Is.True);
        }

        [Test]
        [LoadScene("../../Scenes/ButtonOnScrollView.unity")]
        public async Task ConstructorWithButton_ButtonInsideScrollRect_PaginatorIsScrollViewObject()
        {
            var buttonResult = await s_finder.FindByNameAsync("Button", reachable: false);
            var button = buttonResult.GameObject.GetComponent<Button>();

            var actual = new ClickAction(button);

            Assert.That(actual.Paginator, Is.Not.Null);
            Assert.That(actual.Paginator!.Name, Is.EqualTo("Scroll View"));
        }

        [Test]
        [Category("Acceptance")]
        [LoadScene("../../Scenes/ButtonOnScrollViewWithMissingScript.unity")]
        public async Task ConstructorWithButton_AncestorHasMissingScript_PaginatorIsScrollViewObject()
        {
            var buttonResult = await s_finder.FindByNameAsync("Button", reachable: false);
            var button = buttonResult.GameObject.GetComponent<Button>();

            var actual = new ClickAction(button);

            Assert.That(actual.Paginator, Is.Not.Null);
            Assert.That(actual.Paginator!.Name, Is.EqualTo("Scroll View"));
        }

        [Test]
        [Category("Acceptance")]
        [LoadScene("../../Scenes/ButtonOnScrollView.unity")]
        public async Task ConstructorWithButton_CaptureConfigPoolIsEmpty_PaginatorIsNull()
        {
            var buttonResult = await s_finder.FindByNameAsync("Button", reachable: false);
            var button = buttonResult.GameObject.GetComponent<Button>();
            await CaptureController.DisposeInstanceAsync();
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(new Config
            {
                OutputPath = PathHelper.CreateTemporaryFilePath("yaml"),
                PaginatorPool = new PaginatorPool(),
            });

            var actual = new ClickAction(button);
            await captureController.StopCaptureAsync(); // teardown

            Assert.That(actual.Paginator, Is.Null);
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task
            ConstructorWithButton_CustomPaginatorRegisteredInCaptureConfig_PaginatorIsCustomPageableObject()
        {
            var pageable = new GameObject("Custom Pageable", typeof(FakePageable));
            var button = new GameObject("Button").AddComponent<Button>();
            button.transform.SetParent(pageable.transform);
            await CaptureController.DisposeInstanceAsync();
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(new Config
            {
                OutputPath = PathHelper.CreateTemporaryFilePath("yaml"),
                PaginatorPool = new PaginatorPool().Register<StubPageablePaginator>(),
            });

            var actual = new ClickAction(button);
            await captureController.StopCaptureAsync(); // teardown

            Assert.That(actual.Paginator, Is.Not.Null);
            Assert.That(actual.Paginator!.Name, Is.EqualTo(pageable.name));
        }

        private static ClickAction CreateActionClickingButtonOnScrollView(SpyButton button, ScrollRect scroller)
        {
            return new ClickAction(
                clickTarget: new ReplayableButton(
                    name: button.gameObject.name,
                    path: button.gameObject.transform.GetPath(),
                    text: null,
                    texture: null),
                clickPosition: new Vector2(2f, 3f),
                notes: null,
                paginator: new ReplayableObject(
                    name: null!,
                    path: scroller.gameObject.transform.GetPath()),
                frameCount: 0,
                unscaledTime: 0f,
                screenshot: null);
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [LoadScene("../../Scenes/ButtonOnScrollView.unity")]
        public async Task ReplayActionAsync_WithPaginator_ReturnsPaginatorToPool()
        {
            var buttonResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var button = buttonResult.GameObject.GetComponent<SpyButton>();
            var scrollerResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(ScrollRect)), reachable: false);
            var scroller = scrollerResult.GameObject.GetComponent<ScrollRect>();

            var replayConfig = new Config { TimeoutSeconds = 0.1f };
            var pooled = replayConfig.PaginatorPool.Rent(scroller);
            replayConfig.PaginatorPool.Return(pooled);

            var sut = CreateActionClickingButtonOnScrollView(button, scroller);
            var controller = ReplayController.Instance;
            controller.SetupTools(replayConfig);
            await sut.ReplayActionAsync(controller);

            var actual = replayConfig.PaginatorPool.Rent(scroller);
            Assert.That(actual, Is.SameAs(pooled));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [LoadScene("../../Scenes/ButtonOnScrollView.unity")]
        public async Task ReplayActionAsync_ReplayConfigPoolIsEmptyAndTargetOffscreen_ThrowsTimeoutException()
        {
            var buttonResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var button = buttonResult.GameObject.GetComponent<SpyButton>();
            var scrollerResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(ScrollRect)), reachable: false);
            var scroller = scrollerResult.GameObject.GetComponent<ScrollRect>();

            var sut = CreateActionClickingButtonOnScrollView(button, scroller);
            var controller = ReplayController.Instance;
            controller.SetupTools(new Config { TimeoutSeconds = 0.1f, PaginatorPool = new PaginatorPool() });
            try
            {
                await sut.ReplayActionAsync(controller);
                Assert.Fail("TimeoutException was not thrown");
            }
            catch (TimeoutException)
            {
                // expected
            }
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../../Scenes/ButtonTest.unity")]
        public async Task RoundTripTest_ClickCapturedObject()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spyResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            var action = new ClickAction(spy.gameObject, new Vector2(2f, 3f));

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(new Config { TimeoutSeconds = 0.1f });
            await replayController.StartReplayAsync(replayConfig);

            Assert.That(spy.WasClicked, Is.True);
        }
    }
}
