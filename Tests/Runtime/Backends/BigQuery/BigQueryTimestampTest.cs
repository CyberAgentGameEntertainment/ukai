// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using NUnit.Framework;

namespace Ukai.Backends.BigQuery
{
    [TestFixture]
    public class BigQueryTimestampTest
    {
        [Test]
        public void ToUtcMicroseconds_Always_ReturnsUtcKind()
        {
            var input = new DateTime(2026, 3, 4, 5, 6, 7, 8, DateTimeKind.Utc);

            var actual = BigQueryTimestamp.ToUtcMicroseconds(input);

            Assert.That(actual.Kind, Is.EqualTo(DateTimeKind.Utc));
        }

        [Test]
        public void ToUtcMicroseconds_LocalInput_ConvertsToUtc()
        {
            var input = new DateTime(2026, 3, 4, 5, 6, 7, 8, DateTimeKind.Local);
            var expected = input.ToUniversalTime();

            var actual = BigQueryTimestamp.ToUtcMicroseconds(input);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void ToUtcMicroseconds_UnspecifiedInput_TreatedAsLocal()
        {
            var input = DateTime.SpecifyKind(new DateTime(2026, 3, 4, 5, 6, 7, 8), DateTimeKind.Unspecified);
            var expectedAsLocal = DateTime.SpecifyKind(input, DateTimeKind.Local).ToUniversalTime();

            var actual = BigQueryTimestamp.ToUtcMicroseconds(input);

            Assert.That(actual, Is.EqualTo(expectedAsLocal));
        }

        [Test]
        public void ToUtcMicroseconds_SubMicrosecondTicks_TruncatesToMicrosecond()
        {
            // 1 tick = 100ns; 1 microsecond = 10 ticks. Add 7 sub-microsecond ticks to a known value.
            var baseValue = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
            var withSubMicroTicks = baseValue.AddTicks(7);
            var expected = baseValue; // ticks below microsecond resolution truncated away

            var actual = BigQueryTimestamp.ToUtcMicroseconds(withSubMicroTicks);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void ToUtcMicroseconds_AlreadyMicrosecondValue_ReturnsEqualValue()
        {
            var input = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc).AddTicks(10); // exactly 1 microsecond

            var actual = BigQueryTimestamp.ToUtcMicroseconds(input);

            Assert.That(actual, Is.EqualTo(input));
        }
    }
}
