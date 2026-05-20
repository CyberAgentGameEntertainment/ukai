// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Collections.Generic;
using NUnit.Framework;
using Ukai.Internals.Serialization;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using UnityEngine;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    [TestFixture]
    public class UkaiResolverTest
    {
        private static UkaiResolver CreateSystemUnderTest(
            out PolymorphicUnionFormatter<IReplayableAction> actionFormatter,
            out PolymorphicUnionFormatter<IReplayableObject> objectFormatter)
        {
            var emptyRegistry = new Dictionary<string, System.Type>();
            actionFormatter = new PolymorphicUnionFormatter<IReplayableAction>(emptyRegistry);
            objectFormatter = new PolymorphicUnionFormatter<IReplayableObject>(emptyRegistry);
            return new UkaiResolver(actionFormatter, objectFormatter);
        }

        [Test]
        public void GetFormatter_IReplayableAction_ReturnsActionFormatter()
        {
            var sut = CreateSystemUnderTest(out var actionFormatter, out _);

            var actual = sut.GetFormatter<IReplayableAction>();

            Assert.That(actual, Is.SameAs(actionFormatter));
        }

        [Test]
        public void GetFormatter_IReplayableObject_ReturnsObjectFormatter()
        {
            var sut = CreateSystemUnderTest(out _, out var objectFormatter);

            var actual = sut.GetFormatter<IReplayableObject>();

            Assert.That(actual, Is.SameAs(objectFormatter));
        }

        [Test]
        public void GetFormatter_UnregisteredType_ReturnsNull()
        {
            var sut = CreateSystemUnderTest(out _, out _);

            var actualString = sut.GetFormatter<string>();
            var actualInt = sut.GetFormatter<int>();
            var actualVector2 = sut.GetFormatter<Vector2>();
            var actualClickAction = sut.GetFormatter<ClickAction>();

            Assert.That(actualString, Is.Null, "string");
            Assert.That(actualInt, Is.Null, "int");
            Assert.That(actualVector2, Is.Null, "Vector2");
            Assert.That(actualClickAction, Is.Null, "ClickAction");
        }
    }
}
