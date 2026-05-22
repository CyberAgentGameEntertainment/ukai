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
    internal partial struct Vector3WrapperForFormatterTest
    {
        public Vector3 Value { get; set; }

        [YamlConstructor]
        public Vector3WrapperForFormatterTest(Vector3 value) { Value = value; }
    }

    [TestFixture]
    public class LegacyCompatibleVector3FormatterTest
    {
        private static YamlSerializerOptions CreateOptions(ILegacyVectorScalarParser scalarParser = null)
        {
            var emptyRegistry = new Dictionary<string, Type>();
            var actionFmt = new PolymorphicUnionFormatter<IReplayableAction>(emptyRegistry);
            var objectFmt = new PolymorphicUnionFormatter<IReplayableObject>(emptyRegistry);
            var vector3Fmt = new LegacyCompatibleVector3Formatter(scalarParser);
            var resolver = CompositeResolver.Create(new IYamlFormatterResolver[]
            {
                new UkaiResolver(actionFmt, objectFmt, vector3Formatter: vector3Fmt),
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
            var yaml = "value: '[1, 2, 3]'\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<Vector3WrapperForFormatterTest>(bytes, options);

            Assert.That(actual.Value, Is.EqualTo(new Vector3(1, 2, 3))
                .Using(new Vector3EqualityComparer(0.001f)));
        }

        [Test]
        public void Deserialize_NewFlowSequence_ReturnsExpectedVector()
        {
            var options = CreateOptions();
            var yaml = "value: [1, 2, 3]\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<Vector3WrapperForFormatterTest>(bytes, options);

            Assert.That(actual.Value, Is.EqualTo(new Vector3(1, 2, 3))
                .Using(new Vector3EqualityComparer(0.001f)));
        }

        [Test]
        public void Deserialize_NullScalar_ReturnsDefault()
        {
            var options = CreateOptions();
            var yaml = "value: \n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<Vector3WrapperForFormatterTest>(bytes, options);

            Assert.That(actual.Value, Is.EqualTo(Vector3.zero)
                .Using(new Vector3EqualityComparer(0.001f)));
        }

        [Test]
        public void Serialize_EmitsFlowSequence()
        {
            var options = CreateOptions();
            var wrapper = new Vector3WrapperForFormatterTest(new Vector3(1, 2, 3));

            var memory = YamlSerializer.Serialize(wrapper, options);
            var yaml = Encoding.UTF8.GetString(memory.Span);

            // VYaml emits flow-sequence for Vector3, e.g. "[1, 2, 3]" or "[1,2,3]"
            Assert.That(yaml, Does.Match(@"\[1[, ]*2[, ]*3\]"));
        }
    }
}
