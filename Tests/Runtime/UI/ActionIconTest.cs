// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using NUnit.Framework;
using Ukai.ReplayableActions;
using TestHelper.Attributes;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.UI
{
    [TestFixture]
    [TestOf(typeof(ActionIcon))]
    public class ActionIconTest
    {
        [Test]
        [CreateScene]
        public void OnPointerClick_WithAction_InvokesOnClickEvent()
        {
            var sut = new GameObject().AddComponent<ActionIcon>();
            var action = new NoteAction { Notes = "Test" };
            sut.Action = action;
            IReplayableAction actualAction = null;
            sut.OnClick += a => actualAction = a;

            sut.OnPointerClick(new PointerEventData(EventSystem.current));

            Assert.That(actualAction, Is.EqualTo(action));
        }

        [Test]
        [CreateScene]
        public void OnPointerClick_WithNullAction_InvokesOnClickEventWithNull()
        {
            var sut = new GameObject().AddComponent<ActionIcon>();
            sut.Action = null;
            IReplayableAction actualAction = new NoteAction();
            sut.OnClick += a => actualAction = a;

            sut.OnPointerClick(new PointerEventData(EventSystem.current));

            Assert.That(actualAction, Is.Null);
        }

        [Test]
        [CreateScene]
        public void OnPointerClick_NoSubscribers_DoesNotThrow()
        {
            var sut = new GameObject().AddComponent<ActionIcon>();
            sut.Action = new NoteAction { Notes = "Test" };

            Assert.That(() => sut.OnPointerClick(new PointerEventData(EventSystem.current)), Throws.Nothing);
        }
    }
}
