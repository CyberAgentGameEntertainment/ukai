// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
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
            actionFormatter = new PolymorphicUnionFormatter<IReplayableAction>(new Dictionary<string, System.Type>());
            objectFormatter = new PolymorphicUnionFormatter<IReplayableObject>(new Dictionary<string, System.Type>());
            return new UkaiResolver(actionFormatter, objectFormatter);
        }

        private static UkaiResolver CreateSystemUnderTestWithFormatters(
            IYamlFormatter<Vector2>? vector2Formatter = null,
            IYamlFormatter<Vector3>? vector3Formatter = null,
            IYamlFormatter<Quaternion>? quaternionFormatter = null,
            IEnumFormatterFactory? enumFormatterFactory = null)
        {
            var actionFormatter =
                new PolymorphicUnionFormatter<IReplayableAction>(new Dictionary<string, System.Type>());
            var objectFormatter =
                new PolymorphicUnionFormatter<IReplayableObject>(new Dictionary<string, System.Type>());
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
            var sut = CreateSystemUnderTestWithFormatters(vector2Formatter: injected);

            var actual = sut.GetFormatter<Vector2>();

            Assert.That(actual, Is.SameAs(injected));
        }

        [Test]
        public void GetFormatter_Vector3_ReturnsInjectedVector3Formatter()
        {
            var injected = new LegacyCompatibleVector3Formatter();
            var sut = CreateSystemUnderTestWithFormatters(vector3Formatter: injected);

            var actual = sut.GetFormatter<Vector3>();

            Assert.That(actual, Is.SameAs(injected));
        }

        [Test]
        public void GetFormatter_Quaternion_ReturnsInjectedQuaternionFormatter()
        {
            var injected = new LegacyCompatibleQuaternionFormatter();
            var sut = CreateSystemUnderTestWithFormatters(quaternionFormatter: injected);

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
