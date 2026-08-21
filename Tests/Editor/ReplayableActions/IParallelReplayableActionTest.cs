// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Ukai.ReplayableActions;
using UnityEditor;

namespace Ukai.Editor.ReplayableActions
{
    [TestFixture]
    public class IParallelReplayableActionTest
    {
        private static IEnumerable<Type> GetIParallelReplayableActionTypes =>
            TypeCache.GetTypesDerivedFrom<IParallelReplayableAction>();

        [TestCaseSource(nameof(GetIParallelReplayableActionTypes))]
        [Test]
        public void CopyFrom_NotCopyFrameCount(Type iParallelReplayableActionType)
        {
            var start = Activator.CreateInstance(iParallelReplayableActionType) as IParallelReplayableAction;
            var prop = iParallelReplayableActionType.GetProperty("FrameCount",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var setter = prop!.GetSetMethod(true);
            setter.Invoke(start, new object[] { 1 });
            Assume.That(start!.FrameCount, Is.EqualTo(1));

            var end = Activator.CreateInstance(iParallelReplayableActionType) as IParallelReplayableAction;
            end!.CopyFrom(start);

            Assert.That(end.FrameCount, Is.EqualTo(0));
        }

        [TestCaseSource(nameof(GetIParallelReplayableActionTypes))]
        [Test]
        public void CopyFrom_NotCopyUnscaledTime(Type iParallelReplayableActionType)
        {
            var start = Activator.CreateInstance(iParallelReplayableActionType) as IParallelReplayableAction;
            var prop = iParallelReplayableActionType.GetProperty("UnscaledTime",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var setter = prop!.GetSetMethod(true);
            setter.Invoke(start, new object[] { 1f });
            Assume.That(start!.UnscaledTime, Is.EqualTo(1f));

            var end = Activator.CreateInstance(iParallelReplayableActionType) as IParallelReplayableAction;
            end!.CopyFrom(start);

            Assert.That(end.UnscaledTime, Is.EqualTo(0));
        }
    }
}
