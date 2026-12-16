// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: https://github.com/SGE-CoreTech/UkaiWorkspace/issues/45
// Test-basis: GLOSSARY.md

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TMPro;
using Ukai.Internals;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using Ukai.TestDoubles;
using Ukai.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ukai.VerifyStrategies
{
    [TestFixture]
    public class VerifyTextStrategyTest
    {
        public enum TextKind
        {
            Text,
            TextMeshProUGUI,
            TextMeshProIn3DSpace,
        }

        public enum Placement
        {
            OutsideUkaiCanvas,
            DirectChildOfUkaiCanvas,
            DeeperDescendantOfUkaiCanvas,
        }

        public enum InactiveGameObject
        {
            Own,
            Parent,
        }

        public enum Edge
        {
            Left,
            Right,
            Top,
            Bottom,
        }

        // How to build the GameObject at the screen center: the root named "Canvas" it is placed under when outside
        // UkaiCanvas, and the component it has.
        private sealed class Kind
        {
            public readonly Func<Transform> CreateRoot;
            public readonly Func<Transform, string, string, Graphic> CreateLabel;

            public Kind(Func<Transform> createRoot, Func<Transform, string, string, Graphic> createLabel)
            {
                CreateRoot = createRoot;
                CreateLabel = createLabel;
            }
        }

        private sealed class Fixture
        {
            public readonly GameObject Panel;
            public readonly Graphic Graphic;

            public GameObject Label => Graphic.gameObject;

            public Fixture(GameObject panel, Graphic graphic)
            {
                Panel = panel;
                Graphic = graphic;
            }
        }

        private const string LabelName = "Label";
        private const string LabelPath = "/Canvas/Panel/Label";
        private const string PanelPath = "/Canvas/Panel";

        // Away from every GameObject the tests create: they are all at the screen center.
        private static readonly Vector2 s_farFromText = Vector2.one;

        private static readonly Dictionary<TextKind, Kind> s_textKinds = new()
        {
            { TextKind.Text, new Kind(() => CreateCanvas(), CreateUguiText) },
            { TextKind.TextMeshProUGUI, new Kind(() => CreateCanvas(), CreateTextMeshProUgui) },
            // The root is a plain GameObject, not a Canvas: this text is drawn in 3D space.
            {
                TextKind.TextMeshProIn3DSpace, new Kind(() => new GameObject("Canvas").transform,
                    (parent, name, text) => CreateTextMeshProIn3DSpace(parent, name, text))
            },
        };

        private static readonly Kind s_image = new(() => CreateCanvas(), CreateImage);

        // Each returns the parent of the GameObject at the screen center.
        private static readonly Dictionary<Placement, Func<Kind, Transform>> s_createPanel = new()
        {
            { Placement.OutsideUkaiCanvas, kind => CreateChild(kind.CreateRoot(), "Panel").transform },
            { Placement.DirectChildOfUkaiCanvas, _ => UkaiCanvas.GetInstance(0).CanvasRoot!.transform },
            {
                Placement.DeeperDescendantOfUkaiCanvas,
                _ => CreateChild(UkaiCanvas.GetInstance(0).CanvasRoot!.transform, "Panel").transform
            },
        };

        private static readonly Dictionary<InactiveGameObject, Func<Fixture, GameObject>> s_gameObjectToDeactivate =
            new()
            {
                { InactiveGameObject.Own, fixture => fixture.Label },
                { InactiveGameObject.Parent, fixture => fixture.Panel },
            };

        // Each returns the position at the given distance inside the edge of the rectangle; negative is outside.
        private static readonly Dictionary<Edge, Func<Rect, float, Vector2>> s_positionFromEdge = new()
        {
            { Edge.Left, (rect, distance) => new Vector2(rect.xMin + distance, rect.center.y) },
            { Edge.Right, (rect, distance) => new Vector2(rect.xMax - distance, rect.center.y) },
            { Edge.Top, (rect, distance) => new Vector2(rect.center.x, rect.yMax - distance) },
            { Edge.Bottom, (rect, distance) => new Vector2(rect.center.x, rect.yMin + distance) },
        };

        // Each creates texts at the screen center, and returns their names from the frontmost to the backmost.
        private static readonly TestCaseData[] s_frontToBackArrangements =
        {
            new TestCaseData((Func<string[]>)(() => CreateTwoSiblingTexts()))
                .SetName("{m}(siblings in the same Canvas, 2)"),
            new TestCaseData((Func<string[]>)(() => CreateThreeSiblingTexts()))
                .SetName("{m}(siblings in the same Canvas, 3)"),
            new TestCaseData((Func<string[]>)CreateTextsOnCanvasesWithDifferentSortingOrders)
                .SetName("{m}(Canvases with different sorting orders, 2)"),
            new TestCaseData((Func<string[]>)CreateTextMeshProsAtDifferentDistances)
                .SetName("{m}(TextMeshPro in 3D space at different distances from the camera, 2)"),
        };

        private static Vector2 ScreenCenter => new Vector2(Screen.width, Screen.height) / 2;

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            UkaiCanvas.DisposeInstance();
        }

        [TearDown]
        public void TearDown()
        {
            UkaiCanvas.DisposeInstance();
        }

        private static T Choose<T>(bool condition, T whenFalse, T whenTrue)
        {
            return new[] { whenFalse, whenTrue }[Convert.ToInt32(condition)];
        }

        private static GameObject CreateChild(Transform parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return child;
        }

        private static Transform CreateCanvas(string name = "Canvas", int sortingOrder = 0)
        {
            var canvas = new GameObject(name).AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            return canvas.transform;
        }

        private static void CreateMainCamera()
        {
            var camera = new GameObject("Main Camera") { tag = "MainCamera" };
            camera.AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -10);
        }

        private static Graphic CreateUguiText(Transform parent, string name, string text)
        {
            var component = CreateChild(parent, name).AddComponent<Text>();
            component.text = text;
            return component;
        }

        private static Graphic CreateTextMeshProUgui(Transform parent, string name, string text)
        {
            var component = CreateChild(parent, name).AddComponent<TextMeshProUGUI>();
            component.text = text;
            return component;
        }

        // On the optical axis of the main camera, so it is at the screen center whatever its parent is.
        private static Graphic CreateTextMeshProIn3DSpace(Transform? parent, string name, string text,
            float distanceFromOrigin = 0)
        {
            var component = new GameObject(name).AddComponent<TextMeshPro>();
            component.text = text;
            component.rectTransform.sizeDelta = new Vector2(2, 1);
            component.transform.position = new Vector3(0, 0, distanceFromOrigin);
            component.transform.SetParent(parent, true);
            return component;
        }

        private static Graphic CreateImage(Transform parent, string name, string text)
        {
            return CreateChild(parent, name).AddComponent<Image>();
        }

        // A full-screen Image on a Canvas in front of everything the tests create.
        private static GameObject CreateCover()
        {
            var cover = CreateChild(CreateCanvas("CoverCanvas", 1), "Cover");
            var rectTransform = cover.GetComponent<RectTransform>();
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            cover.AddComponent<Image>();
            return cover;
        }

        // Creates a GameObject named "Label" at the screen center; outside UkaiCanvas its path is "/Canvas/Panel/Label".
        private static async Task<Fixture> CreateFixtureAsync(Kind kind, string text = "", bool inactive = false,
            bool disabled = false, Placement placement = Placement.OutsideUkaiCanvas, bool raycastTarget = false,
            bool hiddenBehindOtherUi = false)
        {
            CreateMainCamera();
            var graphic = kind.CreateLabel(s_createPanel[placement](kind), LabelName, text);
            graphic.raycastTarget = raycastTarget;
            graphic.enabled = !disabled;
            graphic.gameObject.SetActive(!inactive);
            CreateCover().SetActive(hiddenBehindOtherUi);

            await Awaitable.NextFrameAsync(); // the Canvas sizes itself to the screen
            return new Fixture(graphic.transform.parent.gameObject, graphic);
        }

        private static string[] CreateTwoSiblingTexts()
        {
            var canvas = CreateCanvas();
            CreateUguiText(canvas, "Front", string.Empty);
            CreateUguiText(canvas, "Back", string.Empty).transform.SetAsFirstSibling();
            return new[] { "Front", "Back" };
        }

        private static string[] CreateThreeSiblingTexts(bool raycastTarget = false)
        {
            var canvas = CreateCanvas();
            var middle = CreateUguiText(canvas, "Middle", string.Empty);
            var front = CreateUguiText(canvas, "Front", string.Empty);
            var back = CreateUguiText(canvas, "Back", string.Empty);
            back.transform.SetAsFirstSibling();
            front.transform.SetAsLastSibling();
            middle.raycastTarget = raycastTarget;
            front.raycastTarget = raycastTarget;
            back.raycastTarget = raycastTarget;
            return new[] { "Front", "Middle", "Back" };
        }

        private static string[] CreateTextsOnCanvasesWithDifferentSortingOrders()
        {
            CreateUguiText(CreateCanvas("FrontCanvas", 1), "Front", string.Empty);
            CreateUguiText(CreateCanvas("BackCanvas"), "Back", string.Empty);
            return new[] { "Front", "Back" };
        }

        private static string[] CreateTextMeshProsAtDifferentDistances()
        {
            CreateMainCamera();
            CreateTextMeshProIn3DSpace(null, "Front", string.Empty);
            CreateTextMeshProIn3DSpace(null, "Back", string.Empty, 5);
            return new[] { "Front", "Back" };
        }

        // Starts a capture session whose pageable components are FakePageable, and returns the path of its YAML file.
        private static async Task<string> StartCaptureAsync()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await CaptureController.Instance.StartCaptureAsync(new Config
            {
                FilePath = path,
                TakeScreenshot = false,
                ShowCapturingWindow = false,
                PaginatorPool = new PaginatorPool().Register<StubPageablePaginator>(),
            });
            return path;
        }

        private static async Task<List<VerifyTextAction>> StopCaptureAndReadVerifyTextActionsAsync(string path)
        {
            await CaptureController.Instance.StopCaptureAsync();
            using var reader = new YamlReader(new Config { FilePath = path, ReadForwardQueueSize = 1000 });
            reader.ReadForward();
            return reader.ReadForwardQueue.OfType<VerifyTextAction>().ToList();
        }

        // Captures the verify action of the only candidate at the screen center, and returns it as written to the
        // capture data.
        private static async Task<VerifyTextAction> FindAndCaptureAsync(string expected = "")
        {
            var path = await StartCaptureAsync();
            var sut = new VerifyTextStrategy();
            var candidate = sut.FindCandidates(ScreenCenter).Single();

            await sut.CaptureAsync(candidate, expected);

            return (await StopCaptureAndReadVerifyTextActionsAsync(path)).Single();
        }

        private static Rect GetScreenRect(Fixture fixture)
        {
            var corners = new Vector3[4];
            fixture.Graphic.rectTransform.GetWorldCorners(corners); // screen positions on an overlay Canvas
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private static IEnumerable<string> TargetNames(IReadOnlyList<VerifyCandidate> candidates)
        {
            return candidates.Select(candidate => candidate.Path.Split('/')[^1]);
        }

        // --- Decision Table Testing (Every rule, Boundary value coverage) ---

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task FindCandidates_ActiveEnabledTextAtScreenPosition_ReturnsCandidate([Values] TextKind textKind)
        {
            await CreateFixtureAsync(s_textKinds[textKind]);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(TargetNames(actual), Is.EqualTo(new[] { LabelName }));
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task FindCandidates_TextNotAtScreenPosition_ReturnsNoCandidates()
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text]);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(s_farFromText);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene]
        public async Task FindCandidates_GameObjectWithoutTextComponentAtScreenPosition_ReturnsNoCandidates()
        {
            await CreateFixtureAsync(s_image);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual, Is.Empty);
        }

        [TestCase(InactiveGameObject.Own)]
        [TestCase(InactiveGameObject.Parent)]
        [CreateScene]
        [Category("Acceptance")]
        public async Task FindCandidates_TextOfInactiveGameObject_ReturnsNoCandidates(InactiveGameObject inactive)
        {
            var fixture = await CreateFixtureAsync(s_textKinds[TextKind.Text]);
            s_gameObjectToDeactivate[inactive](fixture).SetActive(false);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task FindCandidates_DisabledText_ReturnsNoCandidates()
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text], disabled: true);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual, Is.Empty);
        }

        [TestCase(Placement.DirectChildOfUkaiCanvas)]
        [TestCase(Placement.DeeperDescendantOfUkaiCanvas)]
        [CreateScene]
        [Category("Acceptance")]
        public async Task FindCandidates_TextUnderUkaiCanvas_ReturnsNoCandidates(Placement placement)
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text], placement: placement);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene]
        public async Task FindCandidates_ScreenPositionJustInsideRectTransform_ReturnsCandidate([Values] Edge edge)
        {
            var fixture = await CreateFixtureAsync(s_textKinds[TextKind.Text]);
            var screenPosition = s_positionFromEdge[edge](GetScreenRect(fixture), 1);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(screenPosition);

            Assert.That(TargetNames(actual), Is.EqualTo(new[] { LabelName }));
        }

        [Test]
        [CreateScene]
        public async Task FindCandidates_ScreenPositionJustOutsideRectTransform_ReturnsNoCandidates(
            [Values] Edge edge)
        {
            var fixture = await CreateFixtureAsync(s_textKinds[TextKind.Text]);
            var screenPosition = s_positionFromEdge[edge](GetScreenRect(fixture), -1);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(screenPosition);

            Assert.That(actual, Is.Empty);
        }

        // --- Equivalence Partitioning (Boundary value coverage) ---

        [TestCaseSource(nameof(s_frontToBackArrangements))]
        [CreateScene]
        [Category("Acceptance")]
        public async Task FindCandidates_MultipleTextsAtScreenPosition_ReturnsCandidatesInFrontToBackOrder(
            Func<string[]> createTexts)
        {
            var expected = createTexts();
            await Awaitable.NextFrameAsync(); // the Canvases size themselves to the screen
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(TargetNames(actual), Is.EqualTo(expected));
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task FindCandidates_UiTextAndTextMeshProIn3DSpaceAtScreenPosition_ReturnsBothCandidates()
        {
            CreateMainCamera();
            CreateUguiText(CreateCanvas(), "UiText", string.Empty);
            CreateTextMeshProIn3DSpace(null, "TextMeshProIn3DSpace", string.Empty);
            await Awaitable.NextFrameAsync(); // the Canvas sizes itself to the screen
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(TargetNames(actual), Is.EquivalentTo(new[] { "UiText", "TextMeshProIn3DSpace" }));
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task FindCandidates_EmptyTextAtScreenPosition_ReturnsCandidateWithEmptyValue()
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text], string.Empty);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual.Single().Value, Is.Empty);
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task
            FindCandidates_TextWithRichTextTagsAtScreenPosition_ReturnsCandidateWithSourceTextIncludingTags()
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text], "<b>Score</b>: 100");
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual.Single().Value, Is.EqualTo("<b>Score</b>: 100"));
        }

        [TestCase("A")]
        [TestCase("Hello")]
        [TestCase("Line1\nLine2")]
        [CreateScene]
        [Category("Acceptance")]
        public async Task FindCandidates_TextAtScreenPosition_ReturnsCandidateWithValueOfTextString(string text)
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text], text);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual.Single().Value, Is.EqualTo(text));
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task FindCandidates_TextAtScreenPosition_ReturnsCandidateWithPathOfText()
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text]);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual.Single().Path, Is.EqualTo(LabelPath));
        }

        [Test]
        [CreateScene]
        public async Task FindCandidates_TextChangedAfterReturn_CandidateValueIsStringAtFindCandidates()
        {
            var fixture = await CreateFixtureAsync(s_textKinds[TextKind.Text], "Before");
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);
            ((Text)fixture.Graphic).text = "After";

            Assert.That(actual.Single().Value, Is.EqualTo("Before"));
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task CaptureAsync_CandidateFromFindCandidates_CapturesVerifyTextActionTargetingTextByNameAndPath()
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text]);

            var actual = await FindAndCaptureAsync();

            Assert.That(actual.Target, Is.EqualTo(new ReplayableObject(LabelName, LabelPath)));
        }

        [TestCase("")]
        [TestCase("A")]
        [TestCase("Hello")]
        [TestCase("Line1\nLine2")]
        [TestCase("<b>Score</b>: 100")]
        [CreateScene]
        [Category("Acceptance")]
        public async Task CaptureAsync_ExpectedGiven_CapturesGivenExpected(string expected)
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text]);

            var actual = await FindAndCaptureAsync(expected);

            Assert.That(actual.Expected, Is.EqualTo(expected));
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task CaptureAsync_CandidateOfTextInsidePageableObject_CapturesActionWithPaginator()
        {
            var fixture = await CreateFixtureAsync(s_textKinds[TextKind.Text]);
            fixture.Panel.AddComponent<FakePageable>();

            var actual = await FindAndCaptureAsync();

            Assert.That(actual.Paginator, Is.EqualTo(new ReplayableObject("Panel", PanelPath)));
        }

        [Test]
        [CreateScene]
        public async Task CaptureAsync_CandidateOfTextOutsidePageableObject_CapturesActionWithoutPaginator()
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text]);

            var actual = await FindAndCaptureAsync();

            Assert.That(actual.Paginator, Is.Null);
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task CaptureAsync_CandidateFromFindCandidates_CapturesActionNotAutoSkippable()
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text]);

            var actual = await FindAndCaptureAsync();

            Assert.That(actual.AutoSkippable, Is.False);
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task
            CaptureAsync_FramesElapsedAfterFindCandidates_CapturesActionWithFrameCountAndTimeAtCaptureAsync()
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text]);
            var path = await StartCaptureAsync();
            var sut = new VerifyTextStrategy();
            var candidate = sut.FindCandidates(ScreenCenter).Single();
            await UniTask.DelayFrame(10);
            var expectedFrameCount = Time.frameCount;
            var expectedUnscaledTime = Time.unscaledTime;

            await sut.CaptureAsync(candidate, string.Empty);

            var actual = (await StopCaptureAndReadVerifyTextActionsAsync(path)).Single();
            Assert.That(actual.FrameCount, Is.EqualTo(expectedFrameCount), "frame count");
            Assert.That(actual.UnscaledTime, Is.EqualTo(expectedUnscaledTime).Within(0.0001f), "time");
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task CaptureAsync_TextDestroyedAfterFindCandidates_LogsWarningAndCapturesNothing()
        {
            var fixture = await CreateFixtureAsync(s_textKinds[TextKind.Text]);
            var path = await StartCaptureAsync();
            var sut = new VerifyTextStrategy();
            var candidate = sut.FindCandidates(ScreenCenter).Single();
            Object.DestroyImmediate(fixture.Label);
            LogAssert.Expect(LogType.Warning, new Regex(Regex.Escape(LabelPath)));

            await sut.CaptureAsync(candidate, string.Empty);

            Assert.That(await StopCaptureAndReadVerifyTextActionsAsync(path), Is.Empty);
        }

        // --- Combinatorial Testing (All combinations) ---

        [Test]
        [CreateScene]
        public async Task
            FindCandidates_ActiveEnabledTextAtScreenPosition_InputsOtherThanCandidacyConditionsDoNotAffectCandidate(
                [Values] bool raycastTarget, [Values] bool hiddenBehindOtherUi)
        {
            await CreateFixtureAsync(s_textKinds[TextKind.Text], raycastTarget: raycastTarget,
                hiddenBehindOtherUi: hiddenBehindOtherUi);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(TargetNames(actual), Is.EqualTo(new[] { LabelName }));
        }

        [Test]
        [CreateScene]
        public async Task FindCandidates_TextNotAtScreenPosition_InputsOtherThanScreenPositionDoNotAffectCandidates(
            [Values] TextKind textKind, [Values] bool gameObjectActive, [Values] bool textEnabled,
            [Values] bool underUkaiCanvas, [Values] bool raycastTarget, [Values] bool hiddenBehindOtherUi)
        {
            await CreateFixtureAsync(s_textKinds[textKind], inactive: !gameObjectActive, disabled: !textEnabled,
                placement: Choose(underUkaiCanvas, Placement.OutsideUkaiCanvas,
                    Placement.DeeperDescendantOfUkaiCanvas),
                raycastTarget: raycastTarget, hiddenBehindOtherUi: hiddenBehindOtherUi);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(s_farFromText);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene]
        public async Task
            FindCandidates_GameObjectWithoutTextComponentAtScreenPosition_InputsOtherThanTextComponentDoNotAffectCandidates(
                [Values] bool gameObjectActive, [Values] bool underUkaiCanvas, [Values] bool raycastTarget,
                [Values] bool hiddenBehindOtherUi)
        {
            await CreateFixtureAsync(s_image, inactive: !gameObjectActive,
                placement: Choose(underUkaiCanvas, Placement.OutsideUkaiCanvas,
                    Placement.DeeperDescendantOfUkaiCanvas),
                raycastTarget: raycastTarget, hiddenBehindOtherUi: hiddenBehindOtherUi);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene]
        public async Task FindCandidates_TextOfInactiveGameObject_InputsOtherThanActiveStateDoNotAffectCandidates(
            [Values] bool atScreenPosition, [Values] TextKind textKind, [Values] bool textEnabled,
            [Values] bool underUkaiCanvas, [Values] bool raycastTarget, [Values] bool hiddenBehindOtherUi)
        {
            await CreateFixtureAsync(s_textKinds[textKind], inactive: true, disabled: !textEnabled,
                placement: Choose(underUkaiCanvas, Placement.OutsideUkaiCanvas,
                    Placement.DeeperDescendantOfUkaiCanvas),
                raycastTarget: raycastTarget, hiddenBehindOtherUi: hiddenBehindOtherUi);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(Choose(atScreenPosition, s_farFromText, ScreenCenter));

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene]
        public async Task FindCandidates_DisabledText_InputsOtherThanEnabledStateDoNotAffectCandidates(
            [Values] bool atScreenPosition, [Values] TextKind textKind, [Values] bool gameObjectActive,
            [Values] bool underUkaiCanvas, [Values] bool raycastTarget, [Values] bool hiddenBehindOtherUi)
        {
            await CreateFixtureAsync(s_textKinds[textKind], inactive: !gameObjectActive, disabled: true,
                placement: Choose(underUkaiCanvas, Placement.OutsideUkaiCanvas,
                    Placement.DeeperDescendantOfUkaiCanvas),
                raycastTarget: raycastTarget, hiddenBehindOtherUi: hiddenBehindOtherUi);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(Choose(atScreenPosition, s_farFromText, ScreenCenter));

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene]
        public async Task FindCandidates_TextUnderUkaiCanvas_InputsOtherThanUkaiCanvasPlacementDoNotAffectCandidates(
            [Values] bool atScreenPosition, [Values] TextKind textKind, [Values] bool gameObjectActive,
            [Values] bool textEnabled, [Values] bool raycastTarget, [Values] bool hiddenBehindOtherUi)
        {
            await CreateFixtureAsync(s_textKinds[textKind], inactive: !gameObjectActive, disabled: !textEnabled,
                placement: Placement.DeeperDescendantOfUkaiCanvas, raycastTarget: raycastTarget,
                hiddenBehindOtherUi: hiddenBehindOtherUi);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(Choose(atScreenPosition, s_farFromText, ScreenCenter));

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [CreateScene]
        public async Task
            FindCandidates_MultipleTextsAtScreenPosition_InputsOtherThanDrawingOrderDoNotAffectCandidateOrder(
                [Values] bool raycastTarget, [Values] bool hiddenBehindOtherUi)
        {
            var expected = CreateThreeSiblingTexts(raycastTarget);
            CreateCover().SetActive(hiddenBehindOtherUi);
            await Awaitable.NextFrameAsync(); // the Canvas sizes itself to the screen
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(TargetNames(actual), Is.EqualTo(expected));
        }

        [Test]
        [CreateScene]
        public async Task FindCandidates_TextAtScreenPosition_InputsOtherThanTextStringDoNotAffectValue(
            [Values] TextKind textKind, [Values] bool raycastTarget, [Values] bool hiddenBehindOtherUi)
        {
            await CreateFixtureAsync(s_textKinds[textKind], "Hello", raycastTarget: raycastTarget,
                hiddenBehindOtherUi: hiddenBehindOtherUi);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual.Single().Value, Is.EqualTo("Hello"));
        }

        [Test]
        [CreateScene]
        public async Task FindCandidates_TextAtScreenPosition_InputsOtherThanPathDoNotAffectPath(
            [Values] TextKind textKind, [Values] bool raycastTarget, [Values] bool hiddenBehindOtherUi)
        {
            await CreateFixtureAsync(s_textKinds[textKind], raycastTarget: raycastTarget,
                hiddenBehindOtherUi: hiddenBehindOtherUi);
            var sut = new VerifyTextStrategy();

            var actual = sut.FindCandidates(ScreenCenter);

            Assert.That(actual.Single().Path, Is.EqualTo(LabelPath));
        }

        [Test]
        [CreateScene]
        public async Task CaptureAsync_ExpectedGiven_InputsOtherThanExpectedDoNotAffectCapturedExpected(
            [Values] TextKind textKind, [Values] bool expectedEqualsValue)
        {
            await CreateFixtureAsync(s_textKinds[textKind], Choose(expectedEqualsValue, "Before", "Hello"));

            var actual = await FindAndCaptureAsync("Hello");

            Assert.That(actual.Expected, Is.EqualTo("Hello"));
        }

        [Test]
        [CreateScene]
        public async Task CaptureAsync_CandidateFromFindCandidates_InputsOtherThanNameAndPathDoNotAffectCapturedTarget(
            [Values] TextKind textKind, [Values] bool expectedEqualsValue)
        {
            await CreateFixtureAsync(s_textKinds[textKind]);

            var actual = await FindAndCaptureAsync(Choose(expectedEqualsValue, "Hello", string.Empty));

            Assert.That(actual.Target, Is.EqualTo(new ReplayableObject(LabelName, LabelPath)));
        }

        [Test]
        [CreateScene]
        public async Task
            CaptureAsync_CandidateOfTextInsidePageableObject_InputsOtherThanPageableObjectDoNotAffectPaginator(
                [Values] TextKind textKind, [Values] bool raycastTarget, [Values] bool hiddenBehindOtherUi)
        {
            var fixture = await CreateFixtureAsync(s_textKinds[textKind], raycastTarget: raycastTarget,
                hiddenBehindOtherUi: hiddenBehindOtherUi);
            fixture.Panel.AddComponent<FakePageable>();

            var actual = await FindAndCaptureAsync();

            Assert.That(actual.Paginator, Is.EqualTo(new ReplayableObject("Panel", PanelPath)));
        }

        [Test]
        [CreateScene]
        public async Task
            CaptureAsync_CandidateOfTextOutsidePageableObject_InputsOtherThanPageableObjectDoNotAffectPaginator(
                [Values] TextKind textKind, [Values] bool raycastTarget, [Values] bool hiddenBehindOtherUi)
        {
            await CreateFixtureAsync(s_textKinds[textKind], raycastTarget: raycastTarget,
                hiddenBehindOtherUi: hiddenBehindOtherUi);

            var actual = await FindAndCaptureAsync();

            Assert.That(actual.Paginator, Is.Null);
        }

        [Test]
        [CreateScene]
        public async Task CaptureAsync_CandidateFromFindCandidates_InputsOtherThanStrategyDoNotAffectAutoSkippable(
            [Values] TextKind textKind, [Values] bool expectedEqualsValue)
        {
            await CreateFixtureAsync(s_textKinds[textKind]);

            var actual = await FindAndCaptureAsync(Choose(expectedEqualsValue, "Hello", string.Empty));

            Assert.That(actual.AutoSkippable, Is.False);
        }
    }
}
