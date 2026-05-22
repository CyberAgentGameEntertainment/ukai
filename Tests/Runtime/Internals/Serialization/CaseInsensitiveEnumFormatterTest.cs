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
using VYaml.Annotations;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    // Wrapper struct defined outside test class to avoid VYaml source generator issues with nested types.
    [YamlObject(NamingConvention.LowerCamelCase)]
    internal partial struct PhaseWrapperForEnumFormatterTest
    {
        public ParallelActionPhase Phase { get; set; }

        [YamlConstructor]
        public PhaseWrapperForEnumFormatterTest(ParallelActionPhase phase) { Phase = phase; }
    }

    [TestFixture]
    public class CaseInsensitiveEnumFormatterTest
    {
        private static YamlSerializerOptions CreateOptions()
        {
            var emptyRegistry = new Dictionary<string, Type>();
            var actionFmt = new PolymorphicUnionFormatter<IReplayableAction>(emptyRegistry);
            var objectFmt = new PolymorphicUnionFormatter<IReplayableObject>(emptyRegistry);
            var resolver = CompositeResolver.Create(new IYamlFormatterResolver[]
            {
                new UkaiResolver(actionFmt, objectFmt),
                UnityResolver.Instance,
                StandardResolver.Instance,
            });
            return new YamlSerializerOptions
            {
                Resolver = resolver,
                NamingConvention = NamingConvention.LowerCamelCase,
            };
        }

        // --- Deserialize PascalCase ---

        [TestCase("Start", ParallelActionPhase.Start)]
        [TestCase("End", ParallelActionPhase.End)]
        [TestCase("Cancel", ParallelActionPhase.Cancel)]
        [TestCase("NotInitialized", ParallelActionPhase.NotInitialized)]
        public void Deserialize_PascalCase_ReturnsExpectedPhase(string yamlValue, ParallelActionPhase expected)
        {
            var options = CreateOptions();
            var yaml = $"phase: {yamlValue}\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<PhaseWrapperForEnumFormatterTest>(bytes, options);

            Assert.That(actual.Phase, Is.EqualTo(expected));
        }

        // --- Deserialize lowerCamelCase ---

        [TestCase("start", ParallelActionPhase.Start)]
        [TestCase("end", ParallelActionPhase.End)]
        [TestCase("cancel", ParallelActionPhase.Cancel)]
        [TestCase("notInitialized", ParallelActionPhase.NotInitialized)]
        public void Deserialize_LowerCamelCase_ReturnsExpectedPhase(string yamlValue, ParallelActionPhase expected)
        {
            var options = CreateOptions();
            var yaml = $"phase: {yamlValue}\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<PhaseWrapperForEnumFormatterTest>(bytes, options);

            Assert.That(actual.Phase, Is.EqualTo(expected));
        }

        // --- Deserialize UPPERCASE ---

        [Test]
        public void Deserialize_UpperCase_ReturnsExpectedPhase()
        {
            var options = CreateOptions();
            var yaml = "phase: START\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            var actual = YamlSerializer.Deserialize<PhaseWrapperForEnumFormatterTest>(bytes, options);

            Assert.That(actual.Phase, Is.EqualTo(ParallelActionPhase.Start));
        }

        // --- Deserialize unknown value ---

        [Test]
        public void Deserialize_UnknownValue_ThrowsException()
        {
            var options = CreateOptions();
            var yaml = "phase: invalid\n";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            Assert.That(() => YamlSerializer.Deserialize<PhaseWrapperForEnumFormatterTest>(bytes, options),
                Throws.Exception);
        }

        // --- Serialize ---

        [Test]
        public void Serialize_Start_EmitsLowerCamelCase()
        {
            var options = CreateOptions();
            var wrapper = new PhaseWrapperForEnumFormatterTest(ParallelActionPhase.Start);

            var memory = YamlSerializer.Serialize(wrapper, options);
            var yaml = Encoding.UTF8.GetString(memory.Span);

            Assert.That(yaml, Does.Contain("start"));
        }

        [Test]
        public void Serialize_NotInitialized_EmitsLowerCamelCase()
        {
            var options = CreateOptions();
            var wrapper = new PhaseWrapperForEnumFormatterTest(ParallelActionPhase.NotInitialized);

            var memory = YamlSerializer.Serialize(wrapper, options);
            var yaml = Encoding.UTF8.GetString(memory.Span);

            Assert.That(yaml, Does.Contain("notInitialized"));
        }
    }
}
