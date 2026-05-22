// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Ukai.Internals.Serialization;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using UnityEngine;
using UnityEngine.TestTools.Utils;
using VYaml.Annotations;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    // Wrapper struct defined outside test class to avoid VYaml source generator issues with nested types.
    [YamlObject(NamingConvention.LowerCamelCase)]
    internal partial struct Vector2WrapperForFormatterTest
    {
        public Vector2 Value { get; set; }

        [YamlConstructor]
        public Vector2WrapperForFormatterTest(Vector2 value) { Value = value; }
    }

    [TestFixture]
    public class LegacyCompatibleVector2FormatterTest
    {
        private static YamlSerializerOptions CreateOptions(ILegacyVectorScalarParser scalarParser = null)
        {
            var emptyRegistry = new Dictionary<string, Type>();
            var actionFmt = new PolymorphicUnionFormatter<IReplayableAction>(emptyRegistry);
            var objectFmt = new PolymorphicUnionFormatter<IReplayableObject>(emptyRegistry);
            var vector2Fmt = new LegacyCompatibleVector2Formatter(scalarParser);
            var resolver = CompositeResolver.Create(new IYamlFormatterResolver[]
            {
                new UkaiResolver(actionFmt, objectFmt, vector2Formatter: vector2Fmt),
                UnityResolver.Instance,
                StandardResolver.Instance,
            });
            return new YamlSerializerOptions
            {
                Resolver = resolver,
                NamingConvention = NamingConvention.LowerCamelCase,
            };
        }

        [Test]
        public void Deserialize_LegacyQuotedScalar_ReturnsExpectedVector()
        {
            var options = CreateOptions();
            var yaml = "value: '[100, 200]'\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<Vector2WrapperForFormatterTest>(bytes, options);

            Assert.That(actual.Value, Is.EqualTo(new Vector2(100, 200))
                .Using(new Vector2EqualityComparer(0.001f)));
        }

        [Test]
        public void Deserialize_NegativeAndFloat_ReturnsExpectedVector()
        {
            var options = CreateOptions();
            var yaml = "value: '[-1.5, 0.0]'\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<Vector2WrapperForFormatterTest>(bytes, options);

            Assert.That(actual.Value, Is.EqualTo(new Vector2(-1.5f, 0f))
                .Using(new Vector2EqualityComparer(0.001f)));
        }

        [Test]
        public void Deserialize_NewFlowSequence_ReturnsExpectedVector()
        {
            var options = CreateOptions();
            var yaml = "value: [1.5, 2.5]\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<Vector2WrapperForFormatterTest>(bytes, options);

            Assert.That(actual.Value, Is.EqualTo(new Vector2(1.5f, 2.5f))
                .Using(new Vector2EqualityComparer(0.001f)));
        }

        [Test]
        public void Deserialize_NullScalar_ReturnsDefault()
        {
            var options = CreateOptions();
            var yaml = "value: \n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<Vector2WrapperForFormatterTest>(bytes, options);

            Assert.That(actual.Value, Is.EqualTo(Vector2.zero)
                .Using(new Vector2EqualityComparer(0.001f)));
        }

        [Test]
        public void Serialize_EmitsFlowSequence()
        {
            var options = CreateOptions();
            var wrapper = new Vector2WrapperForFormatterTest(new Vector2(1, 2));

            var memory = YamlSerializer.Serialize(wrapper, options);
            var yaml = Encoding.UTF8.GetString(memory.Span);

            // VYaml emits flow-sequence for Vector2, e.g. "[1, 2]" or "[1,2]"
            Assert.That(yaml, Does.Match(@"\[1[, ]*2\]"));
        }

        [Test]
        public void Deserialize_DelegatesToScalarParser_WhenQuotedScalarInput()
        {
            var spy = new ScalarParserSpy(returnValue: new Vector2(100, 200));
            var options = CreateOptions(scalarParser: spy);
            var yaml = "value: '[100, 200]'\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            YamlSerializer.Deserialize<Vector2WrapperForFormatterTest>(bytes, options);

            Assert.That(spy.LastVector2Input, Is.EqualTo("[100, 200]"));
        }

        // --- Spy ---

        private class ScalarParserSpy : ILegacyVectorScalarParser
        {
            public string LastVector2Input { get; private set; }
            private readonly Vector2 _returnValue;

            public ScalarParserSpy(Vector2 returnValue = default)
            {
                _returnValue = returnValue;
            }

            public Vector2 ParseVector2(string raw)
            {
                LastVector2Input = raw;
                return _returnValue;
            }

            public Vector3 ParseVector3(string raw) => throw new NotImplementedException();
            public Quaternion ParseQuaternion(string raw) => throw new NotImplementedException();
        }
    }
}

