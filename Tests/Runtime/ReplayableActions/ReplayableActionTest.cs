// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using NUnit.Framework;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class ReplayableActionTest
    {
        [Test]
        [Category("Acceptance")]
        public void AutoSkippable_Initially_IsFalse()
        {
            var sut = new NoteAction();

            Assert.That(sut.AutoSkippable, Is.False);
        }
    }
}
