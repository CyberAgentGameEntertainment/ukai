// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: https://github.com/SGE-CoreTech/UkaiWorkspace/issues/45
// Test-basis: GLOSSARY.md

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.Exceptions;
using TMPro;
using Ukai.Exceptions;
using Ukai.ReplayableActions.Objects;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class VerifyTextActionTest
    {
        public enum TextComponent
        {
            Text,
            TextMeshProUGUI,
            TextMeshPro,
        }

        private const string TargetName = "Score";
        private const string NextNoteActionLog = "Note: next";

        private const string NextNoteActionYaml = @"---
!NoteAction
notes: next
frameCount: 0
unscaledTime: 0
screenshot: null
";

        // Each creates the verify target with the given text: the uGUI components on a Canvas, TextMeshPro in 3D space.
        private static readonly Dictionary<TextComponent, Func<string, GameObject>> s_createTarget = new()
        {
            { TextComponent.Text, text => CreateText(CreateCanvas(), text).gameObject },
            {
                TextComponent.TextMeshProUGUI, text =>
                {
                    var target = CreateChild(CreateCanvas(), TargetName);
                    target.AddComponent<TextMeshProUGUI>().text = text;
                    return target;
                }
            },
            {
                TextComponent.TextMeshPro, text =>
                {
                    var target = new GameObject(TargetName);
                    target.AddComponent<TextMeshPro>().text = text;
                    return target;
                }
            },
        };

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ReplayController.DisposeInstance();
        }

        private static GameObject CreateChild(Transform parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return child;
        }

        private static Transform CreateCanvas()
        {
            _ = new GameObject("EventSystem", typeof(EventSystem));
            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            return canvas.transform;
        }

        private static Text CreateText(Transform parent, string text)
        {
            var component = CreateChild(parent, TargetName).AddComponent<Text>();
            component.text = text;
            return component;
        }

        // A full-screen Image in front of the siblings created before it: they cannot be reached by a raycast.
        private static GameObject CreateCover(Transform canvas)
        {
            var cover = CreateChild(canvas, "Cover");
            var rectTransform = cover.GetComponent<RectTransform>();
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            cover.AddComponent<Image>();
            return cover;
        }

        // A pageable component of the cascade type: only the first page is active, and the target is on the second.
        private static (GameObject pageable, GameObject secondPage, Text text) CreateTextOnSecondPage(
            Transform canvas, string text)
        {
            var pageable = CreateChild(canvas, "Pageable");
            pageable.AddComponent<FakePageable>();
            CreateChild(pageable.transform, "Page1");
            var secondPage = CreateChild(pageable.transform, "Page2");
            secondPage.SetActive(false);
            return (pageable, secondPage, CreateText(secondPage.transform, text));
        }

        private static VerifyTextAction CreateSystemUnderTest(GameObject target, string expected,
            bool autoSkippable = false, IReplayableObject? paginator = null)
        {
            return new VerifyTextAction
            {
                Target = new ReplayableObject(target),
                Expected = expected,
                AutoSkippable = autoSkippable,
                Paginator = paginator,
            };
        }

        private static ReplayController SetupController(Config config)
        {
            var controller = ReplayController.Instance;
            controller.SetupTools(config);
            return controller;
        }

        private static Config CreateConfigWithCascadePaginator()
        {
            return new Config
            {
                TimeoutSeconds = 0.1f,
                PaginatorPool = new PaginatorPool().Register<FakeCascadePaginator>(),
            };
        }

        private static async UniTask ActivateAfterAsync(GameObject gameObject, float seconds)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(seconds), ignoreTimeScale: true);
            gameObject.SetActive(true);
        }

        private static async UniTask SetTextAfterAsync(Text text, string value, float seconds)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(seconds), ignoreTimeScale: true);
            text.text = value;
        }

        // Replays the capture data of a VerifyTextAction (target: /Canvas/Score, expected: "Score: 100") followed by
        // a NoteAction through ReplayController, and returns the exception that stopped the replay, if any.
        private static async Task<Exception?> ReplayFollowedByNoteActionAsync(bool autoSkippable, SpyLogger spyLogger)
        {
            var yaml = $@"---
!VerifyTextAction
autoSkippable: {autoSkippable.ToString().ToLowerInvariant()}
frameCount: 0
unscaledTime: 0
screenshot: null
target: !ReplayableObject
  name: {TargetName}
  path: /Canvas/{TargetName}
expected: ""Score: 100""
" + NextNoteActionYaml;
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, yaml);
            var config = new Config
            {
                FilePath = path,
                ShowActionSequenceWindow = false, // an exception stops the replay instead of pausing it
                TimeoutSeconds = 0.1f,
                Logger = spyLogger,
                Verbose = true,
            };

            return await AsyncAssert.CatchAsync<Exception>(() => ReplayController.Instance.StartReplayAsync(config));
        }

        private static IEnumerable<string> Warnings(SpyLogger spyLogger)
        {
            return spyLogger.Logs.Where(x => x.LogType == LogType.Warning).Select(x => x.Message);
        }

        [TestCase(TextComponent.Text)]
        [TestCase(TextComponent.TextMeshProUGUI)]
        [TestCase(TextComponent.TextMeshPro)]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayActionAsync_TextEqualsExpected_CompletesSuccessfully(TextComponent textComponent)
        {
            var target = s_createTarget[textComponent]("Score: 100");
            var sut = CreateSystemUnderTest(target, "Score: 100");
            var controller = SetupController(new Config { TimeoutSeconds = 0.1f });

            var actual = await AsyncAssert.CatchAsync<Exception>(() => sut.ReplayActionAsync(controller));

            Assert.That(actual, Is.Null);
        }

        [TestCase(true, "Score: 99", TestName = "{m}(target: ExistsAtStart, text: BecomesEqualLater)")]
        [TestCase(false, "Score: 100", TestName = "{m}(target: AppearsLater, text: EqualOnAppearance)")]
        [TestCase(false, "Score: 99", TestName = "{m}(target: AppearsLater, text: BecomesEqualLater)")]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayActionAsync_TextEqualsExpectedAfterWaitingWithinTimeout_CompletesSuccessfully(
            bool existsAtStart, string textOnAppearance)
        {
            var text = CreateText(CreateCanvas(), textOnAppearance);
            text.gameObject.SetActive(existsAtStart);
            var sut = CreateSystemUnderTest(text.gameObject, "Score: 100");
            var controller = SetupController(new Config { TimeoutSeconds = 1f });
            var arrangement = UniTask.WhenAll(
                ActivateAfterAsync(text.gameObject, 0.3f),
                SetTextAfterAsync(text, "Score: 100", 0.6f));

            await sut.ReplayActionAsync(controller);
            var actual = (text.gameObject.activeInHierarchy, text.text); // the state the action completed in
            await arrangement;

            Assert.That(actual, Is.EqualTo((true, "Score: 100")));
        }

        [TestCase("Score: 100", "Score: 99")]
        [TestCase("Score", "Score: 100")]
        [TestCase("Sc.re", "Score")]
        [CreateScene]
        public async Task ReplayActionAsync_TextNeverEqualsExpected_ThrowsVerifyException(string expected,
            string actualText)
        {
            var text = CreateText(CreateCanvas(), actualText);
            var sut = CreateSystemUnderTest(text.gameObject, expected, autoSkippable: false);
            var controller = SetupController(new Config { TimeoutSeconds = 0.1f });

            var actual = await AsyncAssert.CatchAsync<VerifyException>(() => sut.ReplayActionAsync(controller));

            Assert.That(actual, Is.Not.Null);
        }

        [Test]
        [CreateScene]
        public async Task ReplayActionAsync_TargetAppearsAndTextEqualsExpectedOnlyAfterTimeout_ThrowsVerifyException()
        {
            var text = CreateText(CreateCanvas(), "Score: 99");
            text.gameObject.SetActive(false);
            var sut = CreateSystemUnderTest(text.gameObject, "Score: 100", autoSkippable: false);
            var controller = SetupController(new Config { TimeoutSeconds = 1f });
            var arrangement = UniTask.WhenAll(
                ActivateAfterAsync(text.gameObject, 0.6f),
                SetTextAfterAsync(text, "Score: 100", 1.2f));

            var actual = await AsyncAssert.CatchAsync<VerifyException>(() => sut.ReplayActionAsync(controller));
            await arrangement;

            Assert.That(actual, Is.Not.Null);
        }

        [Test]
        [CreateScene]
        public async Task ReplayActionAsync_TargetNotFoundUntilTimeout_ThrowsTimeoutException()
        {
            var sut = new VerifyTextAction
            {
                Target = new ReplayableObject(name: TargetName, path: $"/Canvas/{TargetName}"),
                Expected = "Score: 100",
                AutoSkippable = false,
            };
            var controller = SetupController(new Config { TimeoutSeconds = 0.1f });

            var actual = await AsyncAssert.CatchAsync<TimeoutException>(() => sut.ReplayActionAsync(controller));

            Assert.That(actual, Is.Not.Null);
        }

        [Test]
        [CreateScene]
        public async Task ReplayActionAsync_TextNeverEqualsExpectedWithAutoSkippable_DoesNotAutoSkip()
        {
            CreateText(CreateCanvas(), "Score: 99");
            var spyLogger = new SpyLogger();

            var actual = await ReplayFollowedByNoteActionAsync(autoSkippable: true, spyLogger);

            Assert.That(actual, Is.TypeOf<VerifyException>(), "exception");
            Assert.That(spyLogger.Logs,
                Has.None.Matches<(LogType, string Message)>(x => x.Message == NextNoteActionLog),
                "next action");
        }

        [Test]
        [CreateScene]
        public async Task ReplayActionAsync_TargetNotFoundUntilTimeoutWithAutoSkippable_AutoSkips()
        {
            var spyLogger = new SpyLogger();

            await ReplayFollowedByNoteActionAsync(autoSkippable: true, spyLogger);

            Assert.That(Warnings(spyLogger), Has.Some.StartsWith("Auto-skipped"), "auto-skip");
            Assert.That(spyLogger.Logs,
                Has.Some.Matches<(LogType, string Message)>(x => x.Message == NextNoteActionLog),
                "next action");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayActionAsync_WithPaginatorAndTargetOnLaterPage_CompletesSuccessfully()
        {
            var (pageable, secondPage, text) = CreateTextOnSecondPage(CreateCanvas(), "Score: 100");
            var sut = CreateSystemUnderTest(text.gameObject, "Score: 100",
                paginator: new ReplayableObject(pageable));
            var controller = SetupController(CreateConfigWithCascadePaginator());

            await sut.ReplayActionAsync(controller);

            Assert.That(secondPage.activeSelf, Is.True); // the Paginator advanced to the page of the target
        }

        [Test]
        [CreateScene]
        public async Task ReplayActionAsync_TargetHasNoTextComponent_ThrowsTimeoutException()
        {
            var target = CreateChild(CreateCanvas(), TargetName);
            target.AddComponent<Image>();
            var sut = CreateSystemUnderTest(target, "Score: 100");
            var controller = SetupController(new Config { TimeoutSeconds = 0.1f });

            var actual = await AsyncAssert.CatchAsync<TimeoutException>(() => sut.ReplayActionAsync(controller));

            Assert.That(actual, Is.Not.Null);
        }

        [Test]
        [CreateScene]
        public async Task ReplayActionAsync_MultipleTextsWithSamePath_ThrowsMultipleGameObjectsMatchingException()
        {
            var canvas = CreateCanvas();
            var text = CreateText(canvas, "Score: 100");
            CreateText(canvas, "Score: 100");
            var sut = CreateSystemUnderTest(text.gameObject, "Score: 100");
            var controller = SetupController(new Config { TimeoutSeconds = 0.1f });

            var actual =
                await AsyncAssert.CatchAsync<MultipleGameObjectsMatchingException>(() =>
                    sut.ReplayActionAsync(controller));

            Assert.That(actual, Is.Not.Null);
        }

        [Test]
        [CreateScene]
        public async Task ReplayActionAsync_TextEqualsExpected_InputsOtherThanTextAndExpectedDoNotAffectCompletion(
            [Values] bool reachable, [Values] bool autoSkippable)
        {
            var canvas = CreateCanvas();
            var text = CreateText(canvas, "Score: 100");
            CreateCover(canvas).SetActive(!reachable);
            var sut = CreateSystemUnderTest(text.gameObject, "Score: 100", autoSkippable);
            var controller = SetupController(new Config { TimeoutSeconds = 0.1f });

            var actual = await AsyncAssert.CatchAsync<Exception>(() => sut.ReplayActionAsync(controller));

            Assert.That(actual, Is.Null);
        }

        [Test]
        [CreateScene]
        public async Task
            ReplayActionAsync_TextEqualsExpectedAfterWaitingWithinTimeout_InputsOtherThanTargetAndTextAndExpectedDoNotAffectCompletion(
                [Values] bool reachable, [Values] bool autoSkippable)
        {
            var canvas = CreateCanvas();
            var text = CreateText(canvas, "Score: 99");
            text.gameObject.SetActive(false);
            CreateCover(canvas).SetActive(!reachable);
            var sut = CreateSystemUnderTest(text.gameObject, "Score: 100", autoSkippable);
            var controller = SetupController(new Config { TimeoutSeconds = 1f });
            var arrangement = UniTask.WhenAll(
                ActivateAfterAsync(text.gameObject, 0.3f),
                SetTextAfterAsync(text, "Score: 100", 0.6f));

            await sut.ReplayActionAsync(controller);
            var actual = (text.gameObject.activeInHierarchy, text.text); // the state the action completed in
            await arrangement;

            Assert.That(actual, Is.EqualTo((true, "Score: 100")));
        }

        [Test]
        [CreateScene]
        public async Task
            ReplayActionAsync_TextNeverEqualsExpected_InputsOtherThanTextAndExpectedAndAutoSkippableDoNotAffectThrowing(
                [Values] bool reachable)
        {
            var canvas = CreateCanvas();
            var text = CreateText(canvas, "Score: 99");
            CreateCover(canvas).SetActive(!reachable);
            var sut = CreateSystemUnderTest(text.gameObject, "Score: 100", autoSkippable: false);
            var controller = SetupController(new Config { TimeoutSeconds = 0.1f });

            var actual = await AsyncAssert.CatchAsync<VerifyException>(() => sut.ReplayActionAsync(controller));

            Assert.That(actual, Is.Not.Null);
        }

        [Test]
        [CreateScene]
        public async Task
            ReplayActionAsync_TargetAppearsAndTextEqualsExpectedOnlyAfterTimeout_InputsOtherThanTargetAndTextAndExpectedAndAutoSkippableDoNotAffectThrowing(
                [Values] bool reachable)
        {
            var canvas = CreateCanvas();
            var text = CreateText(canvas, "Score: 99");
            text.gameObject.SetActive(false);
            CreateCover(canvas).SetActive(!reachable);
            var sut = CreateSystemUnderTest(text.gameObject, "Score: 100", autoSkippable: false);
            var controller = SetupController(new Config { TimeoutSeconds = 1f });
            var arrangement = UniTask.WhenAll(
                ActivateAfterAsync(text.gameObject, 0.6f),
                SetTextAfterAsync(text, "Score: 100", 1.2f));

            var actual = await AsyncAssert.CatchAsync<VerifyException>(() => sut.ReplayActionAsync(controller));
            await arrangement;

            Assert.That(actual, Is.Not.Null);
        }

        [Test]
        [CreateScene]
        public async Task
            ReplayActionAsync_TextNeverEqualsExpectedWithAutoSkippable_InputsOtherThanTextAndExpectedAndAutoSkippableDoNotAffectAutoSkip(
                [Values] bool reachable)
        {
            var canvas = CreateCanvas();
            CreateText(canvas, "Score: 99");
            CreateCover(canvas).SetActive(!reachable);
            var spyLogger = new SpyLogger();

            var actual = await ReplayFollowedByNoteActionAsync(autoSkippable: true, spyLogger);

            Assert.That(actual, Is.TypeOf<VerifyException>(), "exception");
            Assert.That(spyLogger.Logs,
                Has.None.Matches<(LogType, string Message)>(x => x.Message == NextNoteActionLog),
                "next action");
        }

        [Test]
        [CreateScene]
        public async Task
            ReplayActionAsync_WithPaginatorAndTargetOnLaterPage_InputsOtherThanTextAndExpectedAndPaginatorDoNotAffectCompletion(
                [Values] bool autoSkippable)
        {
            var (pageable, secondPage, text) = CreateTextOnSecondPage(CreateCanvas(), "Score: 100");
            var sut = CreateSystemUnderTest(text.gameObject, "Score: 100", autoSkippable,
                paginator: new ReplayableObject(pageable));
            var controller = SetupController(CreateConfigWithCascadePaginator());

            await sut.ReplayActionAsync(controller);

            Assert.That(secondPage.activeSelf, Is.True); // the Paginator advanced to the page of the target
        }
    }
}
