// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Ukai.Datastore;
using Ukai.Internals;
using Ukai.Internals.Serialization;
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
        private const string LegacyTestDataPath =
            "Packages/jp.co.cyberagent.ukai/Tests/TestData/Legacy/";

        private const string ParallelActionTestDataPath =
            "Packages/jp.co.cyberagent.ukai/Tests/TestData/";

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
            var actionFmt = new PolymorphicUnionFormatter<IReplayableAction>(tagToType);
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
            var path = Path.GetFullPath(LegacyTestDataPath + "Vector2ScalarFormat.yaml");
            var bytes = File.ReadAllBytes(path);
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
            var path = Path.GetFullPath(LegacyTestDataPath + "Vector3AndQuaternionScalarFormat.yaml");
            var bytes = File.ReadAllBytes(path);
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
            var path = Path.GetFullPath(LegacyTestDataPath + "PascalCaseEnumFormat.yaml");
            var bytes = File.ReadAllBytes(path);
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
            var path = Path.GetFullPath(LegacyTestDataPath + "NullAndEmptyValues.yaml");
            var bytes = File.ReadAllBytes(path);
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
        public void ReadForward_NewFormatFixture_StillDeserializes()
        {
            var path = Path.GetFullPath(ParallelActionTestDataPath + "ParallelActionTest.yaml");
            var bytes = File.ReadAllBytes(path);
            var options = CreateProductionOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);

            Assert.That(() => sut.ReadForward(), Throws.Nothing, "no exception thrown");
            Assert.That(sut.ReadForwardQueue, Is.Not.Empty, "queue is populated");
        }
    }
}
