// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using UnityEngine;
using VYaml.Serialization;

namespace Ukai.Internals
{
    [TestFixture]
    public class YamlReaderTest
    {
        // Load fixtures as TextAssets rather than project-relative file paths so they are bundled
        // into player builds (test-helper copies [LoadAsset] targets into a temporary Resources
        // folder). A plain path resolves against the working directory, which does not exist in a
        // standalone player and throws DirectoryNotFoundException.
        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/YamlUtilsTest.yaml")]
        private TextAsset _yamlUtilsTest = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/ParallelActionTest.yaml")]
        private TextAsset _parallelActionTest = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/ParallelActionTestNested.yaml")]
        private TextAsset _parallelActionTestNested = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/ParallelActionTestInvalidNoEnd.yaml")]
        private TextAsset _parallelActionTestInvalidNoEnd = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/ParallelActionTestInvalidNoStart.yaml")]
        private TextAsset _parallelActionTestInvalidNoStart = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/ParallelActionTestCancel.yaml")]
        private TextAsset _parallelActionTestCancel = null!;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            LoadAssetAttribute.LoadAssets(this);
        }

        // YamlReader(Config) reads from Config.FilePath, but in a player build the loaded fixture is
        // an in-memory TextAsset with no backing file. Materialize it to a temporary file so the
        // existing path-based constructor works unchanged in both Editor and player.
        private static string Materialize(TextAsset fixture)
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, fixture.text);
            return path;
        }

        // TODO: update for VYaml in Step 3 — YAML fixture format changes with VYaml (flow sequences, camelCase, etc.)
        [Test]
        public void ReadForward_QueueSizeLessThanYamlDocuments_ReadQueueSize()
        {
            var config = new Config
            {
                FilePath = Materialize(_yamlUtilsTest),
                ReadForwardQueueSize = 3,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(3));
        }

        // TODO: update for VYaml in Step 3 — YAML fixture format changes with VYaml
        [Test]
        public void ReadForward_QueueSizeGraterThanYamlDocuments_ReadAllEntries()
        {
            var config = new Config
            {
                FilePath = Materialize(_yamlUtilsTest),
                ReadForwardQueueSize = 10,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(7));
        }

        // TODO: update for VYaml in Step 3 — YAML fixture format changes with VYaml
        [Test]
        public void ReadForward_ParallelAction_ReadUntilEndEntry()
        {
            var config = new Config
            {
                FilePath = Materialize(_parallelActionTest),
                ReadForwardQueueSize = 3,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(5));
            // 0: serial action
            // 1: serial action
            // 2: parallel action (0) start
            // 3: serial action
            // 4: parallel action (0) end
            // 5: serial action (not read in this test)
        }

        // TODO: update for VYaml in Step 3 — YAML fixture format changes with VYaml
        [Test]
        public void ReadForward_ParallelActionNested_ReadUntilEndEntry()
        {
            var config = new Config
            {
                FilePath = Materialize(_parallelActionTestNested),
                ReadForwardQueueSize = 3,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(6));
            // 0: serial action
            // 1: serial action
            // 2: parallel action (0) start
            // 3: parallel action (1) start
            // 4: parallel action (0) end
            // 5: parallel action (1) end
            // 6: serial action (not read in this test)
        }

        // TODO: update for VYaml in Step 3 — YAML fixture format changes with VYaml
        [Test]
        public void ReadForward_ParallelActionNested_CopyEndPropertiesToStart()
        {
            var config = new Config
            {
                FilePath = Materialize(_parallelActionTestNested),
                ReadForwardQueueSize = 3,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assume.That(sut.ReadForwardQueue, Has.Count.EqualTo(6));

            var actions = sut.ReadForwardQueue.ToArray();
            var dragStart = (DragAction)actions[2];
            Assume.That(dragStart.ActionPhase, Is.EqualTo(ParallelActionPhase.Start));
            Assert.That(dragStart.Invalid, Is.False, "dragStart.Invalid");
            Assert.That(dragStart.EndPosition, Is.EqualTo(new Vector2(529, 400)), "dragStart.EndPosition");
            Assert.That(dragStart.Notes, Is.EqualTo("drag end notes"), "dragStart.Notes");
            Assert.That(dragStart.Duration, Is.EqualTo(1.0f), "dragStart.Duration");

            var dragStart2 = (DragAction)actions[3];
            Assume.That(dragStart2.ActionPhase, Is.EqualTo(ParallelActionPhase.Start));
            Assert.That(dragStart2.Invalid, Is.False, "dragStart2.Invalid");
            Assert.That(dragStart2.EndPosition, Is.EqualTo(new Vector2(300, 200)), "dragStart2.EndPosition");
            Assert.That(dragStart2.Notes, Is.EqualTo("click end notes"), "dragStart2.Notes");
            Assert.That(dragStart2.Duration, Is.EqualTo(2.0f), "dragStart2.Duration");
        }

        // TODO: update for VYaml in Step 3 — YAML fixture format changes with VYaml
        [Test]
        public void ReadForward_ParallelActionNoEnd_MarkStartEntryAsInvalid()
        {
            var config = new Config
            {
                FilePath = Materialize(_parallelActionTestInvalidNoEnd),
                ReadForwardQueueSize = 3,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(5)); // read until EOF
            // 0: serial action
            // 1: serial action
            // 2: parallel action (0) start (no end)
            // 3: serial action
            // 4: serial action

            var actions = sut.ReadForwardQueue.ToArray();
            var dragStart = (DragAction)actions[2];
            Assume.That(dragStart.ActionPhase, Is.EqualTo(ParallelActionPhase.Start));
            Assert.That(dragStart.Invalid, Is.True);
        }

        // TODO: update for VYaml in Step 3 — YAML fixture format changes with VYaml
        [Test]
        public void ReadForward_ParallelActionNoStart_MarkEndEntryAsInvalid()
        {
            var config = new Config
            {
                FilePath = Materialize(_parallelActionTestInvalidNoStart),
                ReadForwardQueueSize = 3,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(3));
            // 0: serial action
            // 1: serial action
            // 2: parallel end (0) start (no start)
            // 3: serial action (not read in this test)
            // 4: serial action (not read in this test)

            var actions = sut.ReadForwardQueue.ToArray();
            var dragEnd = (DragAction)actions[2];
            Assume.That(dragEnd.ActionPhase, Is.EqualTo(ParallelActionPhase.End));
            Assert.That(dragEnd.Invalid, Is.True);
        }

        // TODO: update for VYaml in Step 3 — YAML fixture format changes with VYaml
        [Test]
        public void ReadForward_ParallelActionCancel_MarkStartAndEndEntryAsInvalid()
        {
            var config = new Config
            {
                FilePath = Materialize(_parallelActionTestCancel),
                ReadForwardQueueSize = 3,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assume.That(sut.ReadForwardQueue, Has.Count.EqualTo(5));
            // 0: serial action
            // 1: serial action
            // 2: parallel action (0) start
            // 3: serial action
            // 4: parallel action (0) cancel
            // 5: serial action (not read in this test)

            var actions = sut.ReadForwardQueue.ToArray();
            var dragStart = (DragAction)actions[2];
            Assume.That(dragStart.ActionPhase, Is.EqualTo(ParallelActionPhase.Cancel));
            Assert.That(dragStart.Invalid, Is.False);

            var dragCancel = (DragAction)actions[4];
            Assume.That(dragCancel.ActionPhase, Is.EqualTo(ParallelActionPhase.Cancel));
            Assert.That(dragCancel.Invalid, Is.False);
        }

        // --- New streaming guarantee tests (VYaml migration) ---

        private static byte[] BuildMultiDocumentBytes(string[] yamlDocuments)
        {
            var sb = new StringBuilder();
            foreach (var doc in yamlDocuments)
            {
                sb.Append("---\n");
                sb.Append(doc);
            }

            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        private static Config CreateDefaultConfig()
        {
            // We need a file path because Config requires FilePath for GetOrCreateSerializerOptions eventually,
            // but the byte[] constructor does not use it — we create a temp path just to satisfy the config.
            return new Config
            {
                FilePath = Path.GetTempFileName(),
                ReadForwardQueueSize = 3,
            };
        }

        private static YamlSerializerOptions CreateDefaultOptions()
        {
            return CreateDefaultConfig().GetOrCreateSerializerOptions();
        }

        [Test]
        public void Constructor_BytesWithMultipleDocuments_ComputesDocumentBoundaries()
        {
            var noteDoc = @"!NoteAction
notes: test
frameCount: 1
unscaledTime: 0.1
screenshot:
";
            var bytes = BuildMultiDocumentBytes(new[] { noteDoc, noteDoc, noteDoc });
            var options = CreateDefaultOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);
            sut.ReadForward();

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(3));
        }

        [Test]
        public void Constructor_EmptyBytes_ConsumesZeroDocuments()
        {
            var bytes = Array.Empty<byte>();
            var options = CreateDefaultOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);
            sut.ReadForward();

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(0));
        }

        [Test]
        public void ReadForward_CalledTwiceWithSmallQueueSize_DoesNotReReadConsumedDocuments()
        {
            var noteDoc = @"!NoteAction
notes: note{0}
frameCount: {0}
unscaledTime: 0.{0}
screenshot:
";
            var docs = new[]
            {
                string.Format(noteDoc, 1),
                string.Format(noteDoc, 2),
                string.Format(noteDoc, 3),
                string.Format(noteDoc, 4),
                string.Format(noteDoc, 5),
            };
            var bytes = BuildMultiDocumentBytes(docs);
            var options = CreateDefaultOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 3);
            sut.ReadForward();

            Assume.That(sut.ReadForwardQueue, Has.Count.EqualTo(3));
            sut.ReadForwardQueue.Dequeue();
            sut.ReadForwardQueue.Dequeue();

            sut.ReadForward();

            // After two dequeues, queue had 1; refill up to 3 → should read 2 new docs (4 and 5)
            // So total in queue: 1 (remaining) + 2 (newly read) = 3
            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(3));
            var remaining = sut.ReadForwardQueue.ToArray();
            var note3 = (NoteAction)remaining[0];
            Assert.That(note3.FrameCount, Is.EqualTo(3));
        }

        [Test]
        public void ReadForward_CalledAfterEof_DoesNotEnqueueAnything()
        {
            var noteDoc = @"!NoteAction
notes: only
frameCount: 1
unscaledTime: 0.1
screenshot:
";
            var bytes = BuildMultiDocumentBytes(new[] { noteDoc });
            var options = CreateDefaultOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);
            sut.ReadForward();              // reads all
            sut.ReadForwardQueue.Dequeue(); // consume it

            sut.ReadForward(); // call after EOF

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(0));
        }

        [Test]
        public void ReadForward_DispatchesByTagThroughUkaiResolver()
        {
            var clickDoc = @"!ClickAction
clickTarget: !ReplayableObject
  name: Btn
  path: /Btn
clickPosition: [1, 2]
notes: dispatch test
paginator:
frameCount: 1
unscaledTime: 0.1
screenshot:
";
            var bytes = BuildMultiDocumentBytes(new[] { clickDoc });
            var options = CreateDefaultOptions();

            using var sut = new YamlReader(bytes, options, queueSize: 10);
            sut.ReadForward();

            Assume.That(sut.ReadForwardQueue, Has.Count.EqualTo(1));
            var action = sut.ReadForwardQueue.Dequeue();

            Assert.That(action, Is.InstanceOf<ClickAction>());
        }

        [Test]
        public void ReadForward_CrossAssemblyTypeRegistered_ProducesConcreteType()
        {
            var config = CreateDefaultConfig();
            config.ReplayableTypes.Add(typeof(FakeClickAction));
            var options = config.GetOrCreateSerializerOptions();

            var fakeDoc = @"!FakeClickAction
clickTarget: !ReplayableObject
  name: FakeBtn
  path: /FakeBtn
clickPosition: [3, 4]
notes: cross-assembly
paginator:
frameCount: 2
unscaledTime: 0.2
screenshot:
";
            var bytes = BuildMultiDocumentBytes(new[] { fakeDoc });

            using var sut = new YamlReader(bytes, options, queueSize: 10);
            sut.ReadForward();

            Assume.That(sut.ReadForwardQueue, Has.Count.EqualTo(1));
            var action = sut.ReadForwardQueue.Dequeue();

            Assert.That(action, Is.InstanceOf<FakeClickAction>());
        }
    }
}
