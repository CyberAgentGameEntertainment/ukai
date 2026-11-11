// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/IntegrationGuide/DataFormat_ja.md

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TestHelper.Attributes;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using UnityEngine;
using UnityEngine.TestTools.Utils;
using VYaml.Annotations;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    [TestFixture]
    public class LegacyFormatCompatibilityTest
    {
        // Load fixtures as TextAssets rather than project-relative file paths so they are bundled
        // into player builds (test-helper copies [LoadAsset] targets into a temporary Resources
        // folder). A plain path resolves against the working directory, which does not exist in a
        // standalone player and throws DirectoryNotFoundException.
        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/Legacy/Vector2ScalarFormat.yaml")]
        private TextAsset _vector2ScalarFormat = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/Legacy/Vector3AndQuaternionScalarFormat.yaml")]
        private TextAsset _vector3AndQuaternionScalarFormat = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/Legacy/PascalCaseEnumFormat.yaml")]
        private TextAsset _pascalCaseEnumFormat = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/Legacy/NullAndEmptyValues.yaml")]
        private TextAsset _nullAndEmptyValues = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/Legacy/InitializeActionTimeoutSecondsKey.yaml")]
        private TextAsset _initializeActionTimeoutSecondsKey = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/ParallelActionTest.yaml")]
        private TextAsset _parallelActionTest = null!;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            LoadAssetAttribute.LoadAssets(this);
        }

        private static YamlSerializerOptions CreateProductionOptions()
        {
            var tagToType = new Dictionary<string, Type>
            {
                ["!ClickAction"] = typeof(ClickAction),
                ["!ClickAndHoldAction"] = typeof(ClickAndHoldAction),
                ["!DragAction"] = typeof(DragAction),
                ["!InitializeAction"] = typeof(InitializeAction),
                ["!MoveAction"] = typeof(MoveAction),
                ["!NoteAction"] = typeof(NoteAction),
                ["!SceneActivatedAction"] = typeof(SceneActivatedAction),
                ["!SceneLoadedAction"] = typeof(SceneLoadedAction),
                ["!SwipeAction"] = typeof(SwipeAction),
                ["!TextInputAction"] = typeof(TextInputAction),
                ["!ToggleAction"] = typeof(ToggleAction),
                ["!TransformAction"] = typeof(TransformAction),
                ["!VerifyActiveSceneAction"] = typeof(VerifyActiveSceneAction),
                ["!ReplayableButton"] = typeof(ReplayableButton),
                ["!ReplayableObject"] = typeof(ReplayableObject),
                ["!ReplayableToggle"] = typeof(ReplayableToggle),
                ["!Metadata"] = typeof(Metadata),
            };
            var actionFmt = new PolymorphicUnionFormatter<ReplayableAction>(tagToType);
            var objectFmt = new PolymorphicUnionFormatter<IReplayableObject>(tagToType);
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

        [Test]
        public void ReadForward_Vector2ScalarFormatFixture_ClickPositionParsed()
        {
            var bytes = _vector2ScalarFormat.bytes;
            var options = CreateProductionOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);
            sut.ReadForward();

            var actions = sut.ReadForwardQueue.ToList();
            var click = (ClickAction)actions[1];
            Assert.That(click.ClickPosition, Is.EqualTo(new Vector2(100, 200))
                .Using(new Vector2EqualityComparer(0.001f)));
        }

        [Test]
        public void ReadForward_Vector3AndQuaternionScalarFormat_TransformActionParsed()
        {
            var bytes = _vector3AndQuaternionScalarFormat.bytes;
            var options = CreateProductionOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);
            sut.ReadForward();

            var actions = sut.ReadForwardQueue.ToList();
            var transform = (TransformAction)actions[1];
            Assert.That(transform.Position, Is.EqualTo(new Vector3(1, 2, 3))
                .Using(new Vector3EqualityComparer(0.001f)), "position");
            Assert.That(transform.Rotation, Is.EqualTo(new Quaternion(0, 0, 0, 1))
                .Using(new QuaternionEqualityComparer(0.001f)), "rotation");
        }

        [Test]
        public void ReadForward_PascalCaseEnumFormat_DragActionPhaseParsed()
        {
            var bytes = _pascalCaseEnumFormat.bytes;
            var options = CreateProductionOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);
            sut.ReadForward();

            var actions = sut.ReadForwardQueue.ToList();
            // DragAction pair: Start is at index 1, End is at index 2
            // YamlReader pairs them: Start action gets data from End, so index 1 has actionPhase=Start after pairing
            var dragStart = (DragAction)actions[1];
            var dragEnd = (DragAction)actions[2];
            Assert.That(dragStart.ActionPhase, Is.EqualTo(ParallelActionPhase.Start), "start action phase");
            Assert.That(dragEnd.ActionPhase, Is.EqualTo(ParallelActionPhase.End), "end action phase");
        }

        [Test]
        public void ReadForward_NullAndEmptyValues_NullAndEmptyStringPreserved()
        {
            var bytes = _nullAndEmptyValues.bytes;
            var options = CreateProductionOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);
            sut.ReadForward();

            var actions = sut.ReadForwardQueue.ToList();
            var click = (ClickAction)actions[1];
            Assert.That(click.Screenshot, Is.Null, "screenshot");
            Assert.That(click.Notes, Is.EqualTo(""), "notes");
            Assert.That(click.Paginator, Is.Null, "paginator");
        }

        [Test]
        public void ReadForward_InitializeActionWithTimeoutSecondsKey_InitializeActionParsed()
        {
            var bytes = _initializeActionTimeoutSecondsKey.bytes;
            var options = CreateProductionOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);

            Assert.That(() => sut.ReadForward(), Throws.Nothing, "no exception thrown");
            var actual = sut.ReadForwardQueue.First() as InitializeAction;
            Assert.That(actual, Is.Not.Null, "first action is InitializeAction");
            Assert.That(actual!.SchemaVersion, Is.EqualTo(6), "schemaVersion");
            Assert.That(actual.ActiveSceneName, Is.EqualTo("TestScene"), "activeSceneName");
        }

        [Test]
        public void ReadForward_NewFormatFixture_StillDeserializes()
        {
            var bytes = _parallelActionTest.bytes;
            var options = CreateProductionOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);

            Assert.That(() => sut.ReadForward(), Throws.Nothing, "no exception thrown");
            Assert.That(sut.ReadForwardQueue, Is.Not.Empty, "queue is populated");
        }
    }
}
