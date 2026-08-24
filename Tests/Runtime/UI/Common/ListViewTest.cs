// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Ukai.UI.Common
{
    [TestFixture]
    public class ListViewTest
    {
        private const float ViewportWidth = 300f;
        private const float ViewportHeight = 100f;

        // Round numbers make the windowing arithmetic easy to verify by hand: row pitch = rowHeight 20
        // + rowSpacing 5 = 25, so 4 rows intersect the 100-high viewport at the top. MaxSecondaryWidth
        // is deliberately NOT the authored 104: the cell prefab's SecondaryLabel is authored at the
        // default maximum, so a test maximum equal to it could not tell "capped by code" apart from
        // "left at the authored width".
        private static readonly ListViewMetrics Metrics = new(paddingLeft: 5f, paddingRight: 5f, paddingTop: 5f,
            paddingBottom: 5f, rowHeight: 20f, rowSpacing: 5f, primaryLeftInset: 24f, labelGap: 4f,
            labelRightMargin: 4f, maxSecondaryWidth: 80f);

        private static ScrollRect CreateScrollRect(string name = "ListScroll")
        {
            // Lazy-if-absent: a test can call this more than once (e.g. two ScrollRects in one
            // dialog), and [CreateScene] guarantees a fresh scene has none yet, so this never
            // duplicates the EventSystem within a test.
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem").AddComponent<EventSystem>();
            }

            // Screen Space - Overlay with no CanvasScaler keeps scaleFactor at 1, so the hand-computed
            // geometry assertions throughout this file (RowTopOffsetOf, RightInsetOf, etc.) stay valid.
            // No GraphicRaycaster: the click-position tests below dispatch straight to a named child
            // via ExecuteHierarchy (see RowClickTarget), so they prove event-bubbling/handler-claiming
            // behavior, not real screen-point hit-testing -- ARowsClickAreaChild_IsTheRowsFirstSibling
            // covers the layering invariant that real hit-testing would otherwise depend on.
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var scrollGo = new GameObject(name, typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(canvasGo.transform, false);
            var scrollRt = (RectTransform)scrollGo.transform;
            scrollRt.sizeDelta = new Vector2(ViewportWidth, ViewportHeight);

            var viewportRt = (RectTransform)new GameObject("Viewport", typeof(RectTransform)).transform;
            viewportRt.SetParent(scrollRt, false);
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.sizeDelta = Vector2.zero;

            var contentRt = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
            contentRt.SetParent(viewportRt, false);
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = Vector2.zero;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.viewport = viewportRt;
            scroll.content = contentRt;
            scroll.horizontal = false;
            // Clamped: the default Elastic mode springs a programmatically set scroll offset back
            // toward the bounds over the following frames, which would make offset-based Arrange
            // steps drift while the test awaits.
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return scroll;
        }

        private static ListView CreateListView(ScrollRect scroll, IItemWidthMeasurer? measurer = null) =>
            new(scroll, Metrics, measurer ?? new StubItemWidthMeasurer { DefaultWidth = 0f });

        private static List<ListViewItem> CreateItems(int count, string secondaryText = "") =>
            Enumerable.Range(0, count)
                .Select(i => new ListViewItem($"Row{i:00}", $"Primary{i:00}", secondaryText))
                .ToList();

        private static string[] ContentChildNames(ScrollRect scroll) =>
            scroll.content.Cast<Transform>().Select(t => t.name).ToArray();

        private static Toggle RowToggle(ScrollRect scroll, string rowName) =>
            scroll.content.Cast<Transform>().First(t => t.name == rowName).GetComponent<Toggle>();

        private static IEnumerable<Toggle> AllRowToggles(ScrollRect scroll) =>
            scroll.content.Cast<Transform>().Select(t => t.GetComponent<Toggle>());

        public enum RowClickPosition
        {
            RowBody,
            Checkbox,
        }

        // ClickArea is the row-body raycast layer authored as the row's first child; Background is
        // the checkbox's raycast layer, a later sibling so it draws (and is hit) on top of ClickArea.
        private static readonly Dictionary<RowClickPosition, string> RowClickTargetNames = new()
        {
            [RowClickPosition.RowBody] = "ClickArea",
            [RowClickPosition.Checkbox] = "Background",
        };

        private static GameObject RowClickTarget(ScrollRect scroll, string rowName, RowClickPosition clickPosition) =>
            scroll.content.Cast<Transform>().First(t => t.name == rowName)
                .Find(RowClickTargetNames[clickPosition]).gameObject;

        private static RectTransform FindLabel(Transform row, string labelName) =>
            (RectTransform)row.GetComponentsInChildren<Text>(true).First(t => t.name == labelName).transform;

        // The content's pivot is authored at its top edge (pivot.y = 1), so a row's content-local
        // yMax is the negated offset of its top edge from the content top.
        private static float RowTopOffsetOf(Transform row) =>
            -UiLayoutUtils.GetLocalRect((RectTransform)row, (RectTransform)row.parent).yMax;

        // Distance from the row's right edge to the label's right edge, in the row's local space.
        private static float RightInsetOf(RectTransform label, RectTransform row) =>
            row.rect.xMax - UiLayoutUtils.GetLocalRect(label, row).xMax;

        private static async Task ScrollToAsync(ScrollRect scroll, float offsetFromTop)
        {
            // The content's anchoredPosition.y is the scrolled-past height for a top-pivot content.
            // ScrollRect fires onValueChanged from its next LateUpdate when the content has moved.
            scroll.content.anchoredPosition = new Vector2(0f, offsetFromTop);
            await Awaitable.NextFrameAsync();
        }

        // --- AttachTo ---

        [Test]
        [CreateScene]
        public void AttachTo_DialogRootWithMoreThanOneScrollRect_AttachesToTheScrollRectWithTheGivenName()
        {
            var dialogRoot = new GameObject("DialogRoot", typeof(RectTransform));
            var otherScroll = CreateScrollRect("OtherScroll");
            otherScroll.transform.SetParent(dialogRoot.transform, false);
            var targetScroll = CreateScrollRect("TargetScroll");
            targetScroll.transform.SetParent(dialogRoot.transform, false);
            // This test exercises AttachTo's real ListViewMetrics.Default (RowHeight 40, RowSpacing 8),
            // unlike the rest of this file's local Metrics (RowHeight 20) -- ViewportHeight (100) isn't
            // tall enough for 3 real rows (3*40 + 2*8 = 136), so this scroll gets its own taller viewport.
            targetScroll.GetComponent<RectTransform>().sizeDelta = new Vector2(ViewportWidth, 200f);
            using var sut = ListView.AttachTo(dialogRoot, "TargetScroll");

            sut.Render(CreateItems(3));

            Assert.That(ContentChildNames(targetScroll), Is.EqualTo(new[] { "Row00", "Row01", "Row02" }),
                "the named ScrollRect's content");
            Assert.That(otherScroll.content.childCount, Is.EqualTo(0), "the other ScrollRect's content");
        }

        // --- Render: row creation ---

        [Test]
        [CreateScene]
        public void Render_AllItemsFitTheViewport_CreatesOneRowPerItemNamedAfterThatItem()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);

            sut.Render(CreateItems(3));

            Assert.That(ContentChildNames(scroll), Is.EqualTo(new[] { "Row00", "Row01", "Row02" }));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public void Render_MoreItemsThanFitTheViewport_OnlyTheRowsIntersectingTheViewportExistUnderTheContent()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            var items = CreateItems(30);

            sut.Render(items);

            // 4 rows (pitch 25) intersect the 100-high viewport at the top.
            Assert.That(ContentChildNames(scroll), Is.EqualTo(new[] { "Row00", "Row01", "Row02", "Row03" }),
                "bound row names");
            Assert.That(scroll.content.childCount, Is.LessThan(items.Count), "bound row count");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public void Render_MoreItemsThanFitTheViewport_SetsTheContentHeightForTheFullItemCount()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);

            sut.Render(CreateItems(30));

            // paddingTop 5 + 30 rows * 20 + 29 spacings * 5 + paddingBottom 5
            Assert.That(scroll.content.rect.height, Is.EqualTo(755f).Within(0.01f), "content height");
            Assert.That(scroll.content.rect.height, Is.GreaterThan(ViewportHeight), "exceeds the viewport height");
        }

        [Test]
        [CreateScene]
        public void Render_MoreItemsThanFitTheViewport_PlacesEachRowAtItsItemsRowTop()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);

            sut.Render(CreateItems(30));

            var rows = scroll.content.Cast<Transform>().ToArray();
            var actualTops = rows.Select(RowTopOffsetOf).ToArray();
            // The row name encodes its item index ("Row07" -> 7); top = paddingTop 5 + index * pitch 25.
            var expectedTops = rows.Select(row => 5f + int.Parse(row.name.Substring(3)) * 25f).ToArray();
            Assert.That(actualTops, Is.EqualTo(expectedTops).Within(0.01f));
        }

        [Test]
        [CreateScene]
        public void Render_EmptyItemList_LeavesNoRowsAndCollapsesTheContentToTheVerticalPadding()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);

            sut.Render(new List<ListViewItem>());

            Assert.That(scroll.content.childCount, Is.EqualTo(0), "content children");
            // paddingTop 5 + paddingBottom 5
            Assert.That(scroll.content.rect.height, Is.EqualTo(10f).Within(0.01f), "content height");
        }

        [Test]
        [CreateScene]
        public async Task Render_FewerItemsThanThePreviousRender_NoRowForARemovedItemRemainsUnderTheScrollRect()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));

            sut.Render(CreateItems(2));
            await Awaitable.NextFrameAsync(); // Destroy() of any discarded cell is deferred to end-of-frame

            var namesUnderScrollRect = scroll.GetComponentsInChildren<Transform>(true).Select(t => t.name);
            Assert.That(namesUnderScrollRect, Does.Not.Contain("Row02"));
        }

        // --- Render: label texts and widths ---

        [Test]
        [CreateScene]
        public void Render_ItemWithPrimaryAndSecondaryText_SetsThePrimaryAndSecondaryLabelTexts()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);

            sut.Render(new List<ListViewItem> { new("Row00", "Alpha Capture", "DeviceAlpha") });

            var row = scroll.content.GetChild(0);
            var (primaryText, secondaryText) = ListViewTestUtils.GetRowTexts(row.gameObject);
            Assert.That(primaryText, Is.EqualTo("Alpha Capture"), "primary label");
            Assert.That(secondaryText, Is.EqualTo("DeviceAlpha"), "secondary label");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public void Render_ItemWithEmptySecondaryText_TheSecondaryLabelHasZeroWidthAndThePrimaryLabelReclaimsIt()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);

            sut.Render(new List<ListViewItem> { new("Row00", "Primary00", "") });

            var row = (RectTransform)scroll.content.GetChild(0);
            Assert.That(FindLabel(row, "SecondaryLabel").rect.width, Is.EqualTo(0f).Within(0.01f),
                "secondary label width");
            // labelRightMargin 4, with no secondary reservation
            Assert.That(RightInsetOf(FindLabel(row, "PrimaryLabel"), row), Is.EqualTo(4f).Within(0.01f),
                "primary label right inset");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public void Render_ItemWithASecondaryTextNarrowerThanTheMaximum_TheSecondaryLabelWidthMatchesTheMeasuredWidth()
        {
            var scroll = CreateScrollRect();
            var stubMeasurer = new StubItemWidthMeasurer { DefaultWidth = 50f }; // below maxSecondaryWidth 80
            using var sut = CreateListView(scroll, stubMeasurer);

            sut.Render(new List<ListViewItem> { new("Row00", "Primary00", "DeviceAlpha") });

            var row = (RectTransform)scroll.content.GetChild(0);
            Assert.That(FindLabel(row, "SecondaryLabel").rect.width, Is.EqualTo(50f).Within(0.01f));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public void Render_ItemWithASecondaryTextWiderThanTheMaximum_TheSecondaryLabelWidthIsCappedAtTheMaximum()
        {
            var scroll = CreateScrollRect();
            var stubMeasurer = new StubItemWidthMeasurer { DefaultWidth = 500f }; // above maxSecondaryWidth 80
            using var sut = CreateListView(scroll, stubMeasurer);

            sut.Render(new List<ListViewItem> { new("Row00", "Primary00", "DeviceWithAVeryLongName") });

            var row = (RectTransform)scroll.content.GetChild(0);
            Assert.That(FindLabel(row, "SecondaryLabel").rect.width, Is.EqualTo(80f).Within(0.01f));
        }

        // --- Render: checked state and scroll reset ---

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public void Render_AfterAPreviousRenderWithCheckedRows_FiresCheckedChangedOnce()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            RowToggle(scroll, "Row01").isOn = true;
            var checkedChangedCount = 0;
            sut.CheckedChanged = () => checkedChangedCount++;

            sut.Render(CreateItems(3));

            Assert.That(checkedChangedCount, Is.EqualTo(1));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public void Render_AfterAPreviousRenderWithCheckedRows_ClearsTheCheckedState()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            RowToggle(scroll, "Row01").isOn = true;

            sut.Render(CreateItems(3));

            Assert.That(sut.CheckedCount, Is.EqualTo(0), "checked count");
            Assert.That(sut.CheckedIndices, Is.Empty, "checked indices");
            Assert.That(AllRowToggles(scroll).Select(t => t.isOn), Has.All.False, "row toggles");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task Render_WhenScrolledAwayFromTheTop_ResetsTheScrollToTheTop()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            var items = CreateItems(30);
            sut.Render(items);
            await ScrollToAsync(scroll, 300f);

            sut.Render(items);

            Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f), "scroll offset");
            Assert.That(ContentChildNames(scroll), Does.Contain("Row00"), "the first item's row");
        }

        // --- SetAllChecked ---

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public void SetAllChecked_True_EveryVisibleRowToggleIsOn()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));

            sut.SetAllChecked(true);

            Assert.That(AllRowToggles(scroll).Select(t => t.isOn), Has.All.True);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public void SetAllChecked_TrueWithMoreItemsThanFitTheViewport_TheCheckedCountEqualsTheFullItemCount()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));

            sut.SetAllChecked(true);

            Assert.That(sut.CheckedCount, Is.EqualTo(30), "checked count");
            Assert.That(sut.CheckedIndices, Is.EqualTo(Enumerable.Range(0, 30)), "checked indices");
        }

        [Test]
        [CreateScene]
        public void SetAllChecked_False_TheCheckedStateIsCleared()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            sut.SetAllChecked(true);

            sut.SetAllChecked(false);

            Assert.That(sut.CheckedCount, Is.EqualTo(0), "checked count");
            Assert.That(sut.CheckedIndices, Is.Empty, "checked indices");
            Assert.That(AllRowToggles(scroll).Select(t => t.isOn), Has.All.False, "row toggles");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public void SetAllChecked_Always_FiresCheckedChangedOnce([Values] bool isOn)
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            var checkedChangedCount = 0;
            sut.CheckedChanged = () => checkedChangedCount++;

            sut.SetAllChecked(isOn);

            Assert.That(checkedChangedCount, Is.EqualTo(1));
        }

        // --- Dispose ---

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task Dispose_Always_DestroysTheBoundRowsAndThePooledCells()
        {
            var scroll = CreateScrollRect();
            var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));

            sut.Dispose();
            await Awaitable.NextFrameAsync(); // Destroy() is deferred to end-of-frame

            Assert.That(scroll.content.childCount, Is.EqualTo(0), "rows under the content");
            Assert.That(scroll.GetComponentsInChildren<Transform>(true).Select(t => t.name),
                Does.Not.Contain("ListViewCellPool"), "pooled cell container under the ScrollRect");
        }

        [Test]
        [CreateScene]
        // Use-after-dispose is this test's subject (double-Dispose idempotency), not a defect.
        [System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness",
            "IDISP016:Don't use disposed instance",
            Justification = "Double-Dispose idempotency is this test's subject")]
        public void Dispose_CalledTwice_CompletesWithoutAnError()
        {
            var scroll = CreateScrollRect();
            var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            sut.Dispose();

            sut.Dispose();

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        [CreateScene]
        public async Task Dispose_ThenTheScrollPositionChanges_CompletesWithoutAnError()
        {
            var scroll = CreateScrollRect();
            var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));
            sut.Dispose();

            await ScrollToAsync(scroll, 300f);

            LogAssert.NoUnexpectedReceived();
        }

        // --- Scrolling (integration) ---

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ScrolledTowardTheEndOfTheList_TheRowsAtThatScrollPositionAreBound()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));

            // 490 lands mid-row on both window edges (not in a spacing gap), keeping the expected
            // range independent of the edge-row overscan allowance.
            await ScrollToAsync(scroll, 490f);

            // Window [490, 590) with pitch 25: row 19 spans [480, 500) and row 23 spans [580, 600),
            // so rows 19 through 23 intersect the viewport.
            Assert.That(ContentChildNames(scroll),
                Is.EqualTo(new[] { "Row19", "Row20", "Row21", "Row22", "Row23" }));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ScrolledTowardTheEndOfTheList_TheNumberOfRowsUnderTheContentDoesNotGrow()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));

            await ScrollToAsync(scroll, 490f);

            // 5 rows (19 through 23, pitch 25) intersect the 100-high viewport at offset 490.
            Assert.That(scroll.content.childCount, Is.EqualTo(5));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ScrolledPastARow_ThatRowsNameIsNoLongerPresentUnderTheScrollRect()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));

            await ScrollToAsync(scroll, 490f); // rows 19-23 intersect; Row00 has been scrolled past

            var namesUnderScrollRect = scroll.GetComponentsInChildren<Transform>(true).Select(t => t.name);
            Assert.That(namesUnderScrollRect, Does.Not.Contain("Row00"));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ScrolledWithinTheList_CheckedChangedIsNotFired()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));
            var checkedChangedCount = 0;
            sut.CheckedChanged = () => checkedChangedCount++;

            await ScrollToAsync(scroll, 490f);

            Assert.That(checkedChangedCount, Is.EqualTo(0));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ARowCheckedThenScrolledOutOfViewAndBack_ThatRowsToggleIsStillOn()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));
            RowToggle(scroll, "Row01").isOn = true;

            await ScrollToAsync(scroll, 490f); // Row01 leaves the viewport
            await ScrollToAsync(scroll, 0f);   // and re-enters

            Assert.That(RowToggle(scroll, "Row01").isOn, Is.True, "toggle");
            Assert.That(sut.CheckedIndices, Does.Contain(1), "checked indices");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public async Task SelectedAllThenScrolledTowardTheEndOfTheList_TheRowsBoundAtThatPositionHaveTheirTogglesOn()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));
            sut.SetAllChecked(true);

            await ScrollToAsync(scroll, 490f);

            Assert.That(AllRowToggles(scroll).Select(t => t.isOn), Has.All.True);
        }

        // --- Row toggles (integration) ---

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public void ARowToggleTurnedOn_CheckedChangedIsFired()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            var checkedChangedCount = 0;
            sut.CheckedChanged = () => checkedChangedCount++;

            RowToggle(scroll, "Row01").isOn = true;

            Assert.That(checkedChangedCount, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ARowToggleTurnedOnWhileScrolledDown_TheCheckedIndicesReportThatItemsIndex()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));
            await ScrollToAsync(scroll, 490f); // rows 19-23 are bound

            RowToggle(scroll, "Row20").isOn = true;

            Assert.That(sut.CheckedCount, Is.EqualTo(1), "checked count");
            // The item index 20, not Row20's position among the bound rows (which is 1).
            Assert.That(sut.CheckedIndices, Is.EqualTo(new[] { 20 }), "checked indices");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public void RowsCheckedInDescendingOrder_TheCheckedIndicesAreInAscendingOrder()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));

            RowToggle(scroll, "Row02").isOn = true;
            RowToggle(scroll, "Row00").isOn = true;

            Assert.That(sut.CheckedIndices, Is.EqualTo(new[] { 0, 2 }));
        }

        // --- Row body vs checkbox clicks (integration) ---

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public void ARowsCheckboxSingleClicked_ThatRowsToggleTurnsOn()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            var checkedChangedCount = 0;
            sut.CheckedChanged = () => checkedChangedCount++;

            PointerUtils.ClickThroughHierarchy(RowClickTarget(scroll, "Row01", RowClickPosition.Checkbox),
                clickCount: 1);

            Assert.That(RowToggle(scroll, "Row01").isOn, Is.True, "toggle");
            Assert.That(sut.CheckedIndices, Does.Contain(1), "checked indices");
            Assert.That(checkedChangedCount, Is.GreaterThanOrEqualTo(1), "CheckedChanged count");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public void ARowBodySingleClicked_ThatRowsToggleStaysOff()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            var checkedChangedCount = 0;
            sut.CheckedChanged = () => checkedChangedCount++;
            var doubleClickedIndices = new List<int>();
            sut.ItemDoubleClicked = index => doubleClickedIndices.Add(index);

            PointerUtils.ClickThroughHierarchy(RowClickTarget(scroll, "Row01", RowClickPosition.RowBody),
                clickCount: 1);

            Assert.That(RowToggle(scroll, "Row01").isOn, Is.False, "toggle");
            Assert.That(sut.CheckedIndices, Is.Empty, "checked indices");
            Assert.That(checkedChangedCount, Is.EqualTo(0), "CheckedChanged count");
            Assert.That(doubleClickedIndices, Is.Empty, "double-clicked indices");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public void ARowBodyPressed_TheToggleIsNeitherSelectedNorShownAsPressed()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            var toggle = RowToggle(scroll, "Row01");

            PointerUtils.PointerDownThroughHierarchy(RowClickTarget(scroll, "Row01", RowClickPosition.RowBody));

            // Selectable.OnPointerDown synchronously (a) selects gameObject in the EventSystem and
            // (b) starts the pressed-color tween, whose first tick runs before StartCoroutine returns
            // -- so both checks are valid immediately, with no frame wait needed.
            Assert.That(EventSystem.current!.currentSelectedGameObject, Is.Not.EqualTo(toggle.gameObject),
                "selected GameObject");
            Assert.That(toggle.targetGraphic.canvasRenderer.GetColor(), Is.EqualTo(toggle.colors.normalColor),
                "checkbox color");
        }

        [Test]
        [Category("Integration")]
        [CreateScene]
        public void ARowsClickAreaChild_IsTheRowsFirstSibling()
        {
            // The click-position tests above dispatch straight to "ClickArea" or "Background" by
            // name, so they only prove event routing once a click has already resolved to one of
            // them. Which one a real click resolves to depends on this sibling order (later siblings
            // draw and raycast on top) -- pin it so reordering the prefab's children fails loudly
            // instead of silently reverting every row click to toggle-anywhere.
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(1));

            var clickArea = RowClickTarget(scroll, "Row00", RowClickPosition.RowBody);
            var checkbox = RowClickTarget(scroll, "Row00", RowClickPosition.Checkbox);

            Assert.That(clickArea.transform.GetSiblingIndex(), Is.LessThan(checkbox.transform.GetSiblingIndex()));
        }

        // --- Row double-clicks (integration) ---

        [TestCase(RowClickPosition.RowBody)]
        [TestCase(RowClickPosition.Checkbox)]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public void ARowDoubleClicked_ItemDoubleClickedIsRaisedWithThatItemsIndex(RowClickPosition clickPosition)
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            var doubleClickedIndices = new List<int>();
            sut.ItemDoubleClicked = index => doubleClickedIndices.Add(index);
            var target = RowClickTarget(scroll, "Row01", clickPosition);

            PointerUtils.ClickThroughHierarchy(target, clickCount: 1);
            PointerUtils.ClickThroughHierarchy(target, clickCount: 2);

            Assert.That(doubleClickedIndices, Is.EqualTo(new[] { 1 }), "double-clicked indices");
            Assert.That(RowToggle(scroll, "Row01").isOn, Is.False, "toggle");
            Assert.That(sut.CheckedIndices, Is.Empty, "checked indices");
        }

        [Test]
        [Category("Integration")]
        [CreateScene]
        public async Task ARowDoubleClickedWhileScrolledDown_ItemDoubleClickedIsRaisedWithThatItemsIndex()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(30));
            var doubleClickedIndices = new List<int>();
            sut.ItemDoubleClicked = index => doubleClickedIndices.Add(index);
            await ScrollToAsync(scroll, 490f); // rows 19-23 are bound

            PointerUtils.Click(RowToggle(scroll, "Row20").gameObject, clickCount: 2);

            // The item index 20, not Row20's position among the bound rows (which is 1).
            Assert.That(doubleClickedIndices, Is.EqualTo(new[] { 20 }));
        }

        [Test]
        [Category("Integration")]
        [CreateScene]
        public void ARowSingleClicked_ItemDoubleClickedIsNotRaised()
        {
            var scroll = CreateScrollRect();
            using var sut = CreateListView(scroll);
            sut.Render(CreateItems(3));
            var doubleClickedIndices = new List<int>();
            sut.ItemDoubleClicked = index => doubleClickedIndices.Add(index);

            PointerUtils.Click(RowToggle(scroll, "Row01").gameObject, clickCount: 1);

            Assert.That(doubleClickedIndices, Is.Empty);
        }
    }
}
