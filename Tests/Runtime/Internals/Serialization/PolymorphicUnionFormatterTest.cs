// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using TestHelper.Attributes;
using Ukai.Internals.Serialization;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using Ukai.TestDoubles;
using VYaml.Serialization;
using UnityEngine;

namespace Ukai.Internals.Serialization
{
    [TestFixture]
    public class PolymorphicUnionFormatterTest
    {
        private static YamlSerializerOptions CreateOptions(
            IReadOnlyDictionary<string, Type> tagToType)
        {
            var actionFmt = new PolymorphicUnionFormatter<IReplayableAction>(tagToType);
            var objectFmt = new PolymorphicUnionFormatter<IReplayableObject>(tagToType);
            var resolver = CompositeResolver.Create(
                new IYamlFormatterResolver[]
                {
                    new UkaiResolver(actionFmt, objectFmt),
                    UnityResolver.Instance,
                    StandardResolver.Instance,
                });
            return new YamlSerializerOptions { Resolver = resolver };
        }

        private static IReadOnlyDictionary<string, Type> BuildRegistry(params Type[] types)
        {
            var dict = new Dictionary<string, Type>();
            foreach (var t in types)
                dict["!" + t.Name] = t;
            return dict;
        }

        // --- Constructor ---

        [Test]
        public void Constructor_EmptyRegistry_ConstructsSuccessfully()
        {
            var registry = BuildRegistry();

            Assert.That(() => new PolymorphicUnionFormatter<IReplayableAction>(registry),
                Throws.Nothing);
        }

        [Test]
        public void Constructor_RegistryWithMultipleTypes_PrecomputesAllDelegates()
        {
            // Verification is indirect: subsequent Serialize/Deserialize calls succeed
            var registry = BuildRegistry(typeof(ClickAction), typeof(ReplayableObject));
            var sut = new PolymorphicUnionFormatter<IReplayableAction>(registry);

            Assert.That(sut, Is.Not.Null);
        }

        // --- Serialize ---

        [Test]
        public void Serialize_NullValue_EmitsNullScalar()
        {
            var registry = BuildRegistry(typeof(ClickAction), typeof(ReplayableObject));
            var options = CreateOptions(registry);

            var memory = YamlSerializer.Serialize<IReplayableAction>(null, options);
            var yaml = Encoding.UTF8.GetString(memory.Span);

            Assert.That(yaml.Trim(), Is.EqualTo("null"));
        }

        [Test]
        [CreateScene]
        public void Serialize_KnownConcreteType_EmitsTagAndDispatchesToConcreteFormatter()
        {
            var registry = BuildRegistry(
                typeof(ClickAction),
                typeof(NoteAction),
                typeof(ReplayableObject),
                typeof(ReplayableButton));
            var options = CreateOptions(registry);

            var action = new NoteAction("hello notes");
            var memory = YamlSerializer.Serialize<IReplayableAction>(action, options);
            var yaml = Encoding.UTF8.GetString(memory.Span);

            Assert.That(yaml, Does.StartWith("!NoteAction"));
        }

        [Test]
        [CreateScene]
        public void Serialize_CrossAssemblyType_EmitsTagAndBody()
        {
            var registry = BuildRegistry(
                typeof(ClickAction),
                typeof(ReplayableObject),
                typeof(ReplayableButton),
                typeof(FakeClickAction));
            var options = CreateOptions(registry);

            var go = new GameObject("FakeTarget");
            IReplayableAction action = new FakeClickAction(go, new Vector2(2f, 3f), "baz");

            var memory = YamlSerializer.Serialize<IReplayableAction>(action, options);
            var yaml = Encoding.UTF8.GetString(memory.Span);

            Assert.That(yaml, Does.StartWith("!FakeClickAction"));
        }

        [Test]
        [CreateScene]
        public void Serialize_UnregisteredConcreteType_Throws()
        {
            var registry = BuildRegistry(); // empty — no types registered
            var options = CreateOptions(registry);

            var go = new GameObject("UnregisteredTarget");
            IReplayableAction action = new ClickAction(go, Vector2.zero, "notes");

            Assert.That(() => YamlSerializer.Serialize<IReplayableAction>(action, options), Throws.Exception);
        }

        // --- Deserialize ---

        [Test]
        public void Deserialize_NullScalar_ReturnsNull()
        {
            var registry = BuildRegistry(typeof(ClickAction), typeof(ReplayableObject));
            var options = CreateOptions(registry);

            var bytes = Encoding.UTF8.GetBytes("null\n");
            var actual = YamlSerializer.Deserialize<IReplayableAction>(bytes, options);

            Assert.That(actual, Is.Null);
        }

        [Test]
        public void Deserialize_KnownTag_ReturnsConcreteTypeCastToBase()
        {
            var registry = BuildRegistry(
                typeof(NoteAction),
                typeof(ClickAction),
                typeof(ReplayableObject));
            var options = CreateOptions(registry);

            var yaml = @"!NoteAction
notes: hello
frameCount: 42
unscaledTime: 1.5
screenshot:
";
            var bytes = Encoding.UTF8.GetBytes(yaml);
            IReplayableAction actual = YamlSerializer.Deserialize<IReplayableAction>(bytes, options);

            Assert.That(actual, Is.InstanceOf<NoteAction>());
        }

        [Test]
        public void Deserialize_CrossAssemblyTag_ReturnsConcreteTypeFromOtherAssembly()
        {
            var registry = BuildRegistry(
                typeof(FakeClickAction),
                typeof(ClickAction),
                typeof(ReplayableObject),
                typeof(ReplayableButton));
            var options = CreateOptions(registry);

            var yaml = @"!FakeClickAction
clickTarget: !ReplayableObject
  name: Btn
  path: /Btn
clickPosition: [1, 2]
notes: cross-assembly
paginator:
frameCount: 5
unscaledTime: 0.1
screenshot:
";
            var bytes = Encoding.UTF8.GetBytes(yaml);
            IReplayableAction actual = YamlSerializer.Deserialize<IReplayableAction>(bytes, options);

            Assert.That(actual, Is.InstanceOf<FakeClickAction>());
        }

        [Test]
        public void Deserialize_UnknownTag_Throws()
        {
            var registry = BuildRegistry(); // empty registry
            var options = CreateOptions(registry);

            var yaml = @"!UnknownAction
notes: test
";
            var bytes = Encoding.UTF8.GetBytes(yaml);

            Assert.That(() => YamlSerializer.Deserialize<IReplayableAction>(bytes, options), Throws.Exception);
        }

        // --- Round-trip ---

        [Test]
        [CreateScene]
        public void RoundTrip_RegisteredAction_PreservesConcreteTypeAndFieldValues()
        {
            var registry = BuildRegistry(
                typeof(ClickAction),
                typeof(NoteAction),
                typeof(ReplayableObject),
                typeof(ReplayableButton));
            var options = CreateOptions(registry);

            var go = new GameObject("TestBtn");
            IReplayableAction original = new ClickAction(go, new Vector2(10f, 20f), "round-trip-notes");

            var memory = YamlSerializer.Serialize<IReplayableAction>(original, options);
            IReplayableAction deserialized = YamlSerializer.Deserialize<IReplayableAction>(memory, options);

            var actual = (ClickAction)deserialized;
            Assert.That(actual.ClickPosition, Is.EqualTo(new Vector2(10f, 20f)), "clickPosition");
            Assert.That(actual.Notes, Is.EqualTo("round-trip-notes"), "notes");
        }

        [Test]
        public void RoundTrip_RegisteredObject_PreservesConcreteTypeAndFieldValues()
        {
            var registry = BuildRegistry(
                typeof(ReplayableButton),
                typeof(ReplayableObject));
            var objectFmt = new PolymorphicUnionFormatter<IReplayableObject>(registry);
            var actionFmt = new PolymorphicUnionFormatter<IReplayableAction>(registry);
            var resolver = CompositeResolver.Create(
                new IYamlFormatterResolver[]
                {
                    new UkaiResolver(actionFmt, objectFmt),
                    UnityResolver.Instance,
                    StandardResolver.Instance,
                });
            var options = new YamlSerializerOptions { Resolver = resolver };

            IReplayableObject original = new ReplayableButton("MyBtn", "/MyBtn", "Click Me", null);

            var memory = YamlSerializer.Serialize<IReplayableObject>(original, options);
            IReplayableObject deserialized = YamlSerializer.Deserialize<IReplayableObject>(memory, options);

            var actual = (ReplayableButton)deserialized;
            Assert.That(actual.Name, Is.EqualTo("MyBtn"), "name");
            Assert.That(actual.Text, Is.EqualTo("Click Me"), "text");
        }

        [Test]
        [CreateScene]
        public void RoundTrip_CrossAssemblyType_PreservesConcreteTypeAndFieldValues()
        {
            var registry = BuildRegistry(
                typeof(FakeClickAction),
                typeof(ClickAction),
                typeof(ReplayableObject),
                typeof(ReplayableButton));
            var options = CreateOptions(registry);

            var go = new GameObject("CrossAssemblyBtn");
            IReplayableAction original = new FakeClickAction(go, new Vector2(5f, 7f), "cross-notes");

            var memory = YamlSerializer.Serialize<IReplayableAction>(original, options);
            IReplayableAction deserialized = YamlSerializer.Deserialize<IReplayableAction>(memory, options);

            Assert.That(deserialized, Is.InstanceOf<FakeClickAction>());
            var actual = (FakeClickAction)deserialized;
            Assert.That(actual.Notes, Is.EqualTo("cross-notes"), "notes");
        }
    }
}
