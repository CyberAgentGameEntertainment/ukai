// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions;
using TestHelper.Attributes;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using UnityEngine;

namespace Ukai.UI
{
    [TestFixture]
    [TestOf(typeof(ActionIcon))]
    public class ActionIconTest
    {
        private static readonly GameObjectFinder s_finder = new(0.1d);

        [Test]
        [CreateScene]
        public async Task OnPointerClick_WithAction_InvokesOnClickEvent()
        {
            var sut = new GameObject("ActionIcon").AddComponent<ActionIcon>();
            var action = new NoteAction { Notes = "Test" };
            sut.Action = action;
            IReplayableAction? actualAction = null;
            sut.OnClick += a => actualAction = a;

            var result = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(ActionIcon)), reachable: false);
            await new UguiClickOperator().OperateAsync(result.GameObject);

            Assert.That(actualAction, Is.EqualTo(action));
        }

        [Test]
        [CreateScene]
        public async Task OnPointerClick_WithNullAction_InvokesOnClickEventWithNull()
        {
            var sut = new GameObject("ActionIcon").AddComponent<ActionIcon>();
            sut.Action = null;
            IReplayableAction? actualAction = new NoteAction();
            sut.OnClick += a => actualAction = a;

            var result = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(ActionIcon)), reachable: false);
            await new UguiClickOperator().OperateAsync(result.GameObject);

            Assert.That(actualAction, Is.Null);
        }

        [Test]
        [CreateScene]
        public async Task OnPointerClick_NoSubscribers_DoesNotThrow()
        {
            var sut = new GameObject("ActionIcon").AddComponent<ActionIcon>();
            sut.Action = new NoteAction { Notes = "Test" };

            var result = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(ActionIcon)), reachable: false);
            await new UguiClickOperator().OperateAsync(result.GameObject);
        }
    }
}
