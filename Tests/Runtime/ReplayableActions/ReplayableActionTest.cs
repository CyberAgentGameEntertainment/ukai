// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: GLOSSARY.md

#nullable enable

using System;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Ukai.Internals.Serialization;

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

        private static Type[] BuiltInActionTypes() => SerializerOptionsFactory.DefaultReplayableTypes
            .Where(x => x.IsSubclassOf(typeof(ReplayableAction)))
            .ToArray();

        [TestCaseSource(nameof(BuiltInActionTypes))]
        [Category("Acceptance")]
        public void AlwaysFullSizeScreenshot_BuiltInAction_ReturnsFalse(Type actionType)
        {
            // Without running a constructor: the built-in types do not share a constructor signature, and the
            // property depends on the type only.
            var sut = (ReplayableAction)RuntimeHelpers.GetUninitializedObject(actionType);

            Assert.That(sut.AlwaysFullSizeScreenshot, Is.False);
        }
    }
}
