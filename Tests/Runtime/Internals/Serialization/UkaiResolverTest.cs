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

        private static UkaiResolver CreateSystemUnderTestWithFormatters(
            out PolymorphicUnionFormatter<IReplayableAction> actionFormatter,
            out PolymorphicUnionFormatter<IReplayableObject> objectFormatter,
            IYamlFormatter<Vector2> vector2Formatter = null,
            IYamlFormatter<Vector3> vector3Formatter = null,
            IYamlFormatter<Quaternion> quaternionFormatter = null,
            IEnumFormatterFactory enumFormatterFactory = null)
        {
            var emptyRegistry = new Dictionary<string, System.Type>();
            actionFormatter = new PolymorphicUnionFormatter<IReplayableAction>(emptyRegistry);
            objectFormatter = new PolymorphicUnionFormatter<IReplayableObject>(emptyRegistry);
            return new UkaiResolver(actionFormatter, objectFormatter,
                vector2Formatter: vector2Formatter,
                vector3Formatter: vector3Formatter,
                quaternionFormatter: quaternionFormatter,
                enumFormatterFactory: enumFormatterFactory);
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
            var actualClickAction = sut.GetFormatter<ClickAction>();

            Assert.That(actualString, Is.Null, "string");
            Assert.That(actualInt, Is.Null, "int");
            Assert.That(actualClickAction, Is.Null, "ClickAction");
        }

        [Test]
        public void GetFormatter_Vector2_ReturnsInjectedVector2Formatter()
        {
            var injected = new LegacyCompatibleVector2Formatter();
            var sut = CreateSystemUnderTestWithFormatters(out _, out _, vector2Formatter: injected);

            var actual = sut.GetFormatter<Vector2>();

            Assert.That(actual, Is.SameAs(injected));
        }

        [Test]
        public void GetFormatter_Vector3_ReturnsInjectedVector3Formatter()
        {
            var injected = new LegacyCompatibleVector3Formatter();
            var sut = CreateSystemUnderTestWithFormatters(out _, out _, vector3Formatter: injected);

            var actual = sut.GetFormatter<Vector3>();

            Assert.That(actual, Is.SameAs(injected));
        }

        [Test]
        public void GetFormatter_Quaternion_ReturnsInjectedQuaternionFormatter()
        {
            var injected = new LegacyCompatibleQuaternionFormatter();
            var sut = CreateSystemUnderTestWithFormatters(out _, out _, quaternionFormatter: injected);

            var actual = sut.GetFormatter<Quaternion>();

            Assert.That(actual, Is.SameAs(injected));
        }

        [Test]
        public void GetFormatter_ParallelActionPhase_ReturnsNonNull()
        {
            var sut = CreateSystemUnderTest(out _, out _);

            var actual = sut.GetFormatter<ParallelActionPhase>();

            Assert.That(actual, Is.Not.Null);
        }

        [Test]
        public void GetFormatter_WithDefaultDependencies_Vector2NonNull()
        {
            var sut = CreateSystemUnderTest(out _, out _);

            var actual = sut.GetFormatter<Vector2>();

            Assert.That(actual, Is.Not.Null);
        }
    }
}
