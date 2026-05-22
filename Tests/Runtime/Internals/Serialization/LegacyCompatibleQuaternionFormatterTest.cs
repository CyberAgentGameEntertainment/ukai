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
    internal partial struct QuaternionWrapperForFormatterTest
    {
        public Quaternion Value { get; set; }

        [YamlConstructor]
        public QuaternionWrapperForFormatterTest(Quaternion value) { Value = value; }
    }

    [TestFixture]
    public class LegacyCompatibleQuaternionFormatterTest
    {
        private static YamlSerializerOptions CreateOptions(ILegacyVectorScalarParser scalarParser = null)
        {
            var emptyRegistry = new Dictionary<string, Type>();
            var actionFmt = new PolymorphicUnionFormatter<IReplayableAction>(emptyRegistry);
            var objectFmt = new PolymorphicUnionFormatter<IReplayableObject>(emptyRegistry);
            var quaternionFmt = new LegacyCompatibleQuaternionFormatter(scalarParser);
            var resolver = CompositeResolver.Create(new IYamlFormatterResolver[]
            {
                new UkaiResolver(actionFmt, objectFmt, quaternionFormatter: quaternionFmt),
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
        public void Deserialize_LegacyQuotedScalar_ReturnsExpectedQuaternion()
        {
            var options = CreateOptions();
            var yaml = "value: '[0, 0, 0, 1]'\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<QuaternionWrapperForFormatterTest>(bytes, options);

            Assert.That(actual.Value, Is.EqualTo(new Quaternion(0, 0, 0, 1))
                .Using(new QuaternionEqualityComparer(0.001f)));
        }

        [Test]
        public void Deserialize_NewFlowSequence_ReturnsExpectedQuaternion()
        {
            var options = CreateOptions();
            var yaml = "value: [0, 0, 0, 1]\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<QuaternionWrapperForFormatterTest>(bytes, options);

            Assert.That(actual.Value, Is.EqualTo(Quaternion.identity)
                .Using(new QuaternionEqualityComparer(0.001f)));
        }

        [Test]
        public void Deserialize_NullScalar_ReturnsDefaultNotIdentity()
        {
            var options = CreateOptions();
            var yaml = "value: \n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<QuaternionWrapperForFormatterTest>(bytes, options);

            // default(Quaternion) is (0,0,0,0), NOT Quaternion.identity which is (0,0,0,1).
            // QuaternionEqualityComparer uses dot-product which is undefined for the zero quaternion,
            // so compare component-by-component instead.
            Assert.That(actual.Value, Is.EqualTo(default(Quaternion)));
        }

        [Test]
        public void Serialize_EmitsFlowSequence()
        {
            var options = CreateOptions();
            var wrapper = new QuaternionWrapperForFormatterTest(Quaternion.identity);

            var memory = YamlSerializer.Serialize(wrapper, options);
            var yaml = Encoding.UTF8.GetString(memory.Span);

            // VYaml emits flow-sequence for Quaternion, e.g. "[0, 0, 0, 1]" or "[0,0,0,1]"
            Assert.That(yaml, Does.Match(@"\[0[, ]*0[, ]*0[, ]*1\]"));
        }
    }
}
