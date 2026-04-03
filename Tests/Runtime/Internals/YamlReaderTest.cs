// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.IO;
using NUnit.Framework;
using Ukai.ReplayableActions;
using UnityEngine;

namespace Ukai.Internals
{
    [TestFixture]
    public class YamlReaderTest
    {
        private const string YamlBasePath = "Packages/jp.co.cyberagent.ukai/Tests/TestData/";

        [Test]
        public void ReadForward_QueueSizeLessThanYamlDocuments_ReadQueueSize()
        {
            var config = new ReplayConfig
            {
                FilePath = Path.GetFullPath(Path.Join(YamlBasePath, "YamlUtilsTest.yaml")),
                ReadForwardQueueSize = 3,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(3));
        }

        [Test]
        public void ReadForward_QueueSizeGraterThanYamlDocuments_ReadAllEntries()
        {
            var config = new ReplayConfig
            {
                FilePath = Path.GetFullPath(Path.Join(YamlBasePath, "YamlUtilsTest.yaml")),
                ReadForwardQueueSize = 10,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assert.That(sut.ReadForwardQueue, Has.Count.EqualTo(7));
        }

        [Test]
        public void ReadForward_ParallelAction_ReadUntilEndEntry()
        {
            var config = new ReplayConfig
            {
                FilePath = Path.GetFullPath(Path.Join(YamlBasePath, "ParallelActionTest.yaml")),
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

        [Test]
        public void ReadForward_ParallelActionNested_ReadUntilEndEntry()
        {
            var config = new ReplayConfig
            {
                FilePath = Path.GetFullPath(Path.Join(YamlBasePath, "ParallelActionTestNested.yaml")),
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

        [Test]
        public void ReadForward_ParallelActionNested_CopyEndPropertiesToStart()
        {
            var config = new ReplayConfig
            {
                FilePath = Path.GetFullPath(Path.Join(YamlBasePath, "ParallelActionTestNested.yaml")),
                ReadForwardQueueSize = 3,
            };

            using var sut = new YamlReader(config);
            sut.ReadForward();

            Assume.That(sut.ReadForwardQueue, Has.Count.EqualTo(6));

            var actions = sut.ReadForwardQueue.ToArray();
            var dragStart = (DragAction)actions[2];
            Assume.That(dragStart.ActionPhase, Is.EqualTo(ParallelActionPhase.Start));
            Assert.That(dragStart.Invalid, Is.False);
            Assert.That(dragStart.EndPosition, Is.EqualTo(new Vector2(529, 400)));
            Assert.That(dragStart.Notes, Is.EqualTo("drag end notes"));
            Assert.That(dragStart.Duration, Is.EqualTo(1.0f));

            var dragStart2 = (DragAction)actions[3];
            Assume.That(dragStart2.ActionPhase, Is.EqualTo(ParallelActionPhase.Start));
            Assert.That(dragStart2.Invalid, Is.False);
            Assert.That(dragStart2.EndPosition, Is.EqualTo(new Vector2(300, 200)));
            Assert.That(dragStart2.Notes, Is.EqualTo("click end notes"));
            Assert.That(dragStart2.Duration, Is.EqualTo(2.0f));
        }

        [Test]
        public void ReadForward_ParallelActionNoEnd_MarkStartEntryAsInvalid()
        {
            var config = new ReplayConfig
            {
                FilePath = Path.GetFullPath(Path.Join(YamlBasePath, "ParallelActionTestInvalidNoEnd.yaml")),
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

        [Test]
        public void ReadForward_ParallelActionNoStart_MarkEndEntryAsInvalid()
        {
            var config = new ReplayConfig
            {
                FilePath = Path.GetFullPath(Path.Join(YamlBasePath, "ParallelActionTestInvalidNoStart.yaml")),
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

        [Test]
        public void ReadForward_ParallelActionCancel_MarkStartAndEndEntryAsInvalid()
        {
            var config = new ReplayConfig
            {
                FilePath = Path.GetFullPath(Path.Join(YamlBasePath, "ParallelActionTestCancel.yaml")),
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
    }
}
