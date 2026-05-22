// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using NUnit.Framework;
using Ukai.Internals.Serialization;
using Ukai.ReplayableActions;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    [TestFixture]
    public class DefaultEnumFormatterFactoryTest
    {
        [Test]
        public void Create_ParallelActionPhase_ReturnsFormatterAssignableToIYamlFormatterOfThatType()
        {
            var sut = new DefaultEnumFormatterFactory();

            var actual = sut.Create(typeof(ParallelActionPhase));

            Assert.That(actual, Is.InstanceOf<IYamlFormatter<ParallelActionPhase>>());
        }

        [Test]
        public void Create_SameTypeTwice_ReturnsSameInstance()
        {
            var sut = new DefaultEnumFormatterFactory();

            var first = sut.Create(typeof(ParallelActionPhase));
            var second = sut.Create(typeof(ParallelActionPhase));

            Assert.That(first, Is.SameAs(second));
        }

        [Test]
        public void Create_DifferentTypes_ReturnDifferentInstances()
        {
            var sut = new DefaultEnumFormatterFactory();

            var parallelActionPhaseFormatter = sut.Create(typeof(ParallelActionPhase));
            var dayOfWeekFormatter = sut.Create(typeof(DayOfWeek));

            Assert.That(parallelActionPhaseFormatter, Is.Not.SameAs(dayOfWeekFormatter));
        }
    }
}
