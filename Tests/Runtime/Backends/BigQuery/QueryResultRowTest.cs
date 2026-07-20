// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Ukai.Backends.BigQuery
{
    [TestFixture]
    public class QueryResultRowTest
    {
        [Test]
        public void GetString_FieldPresent_ReturnsValue()
        {
            var sut = new QueryResultRow(new Dictionary<string, object?> { ["title"] = "Captured Title" });

            Assert.That(sut.GetString("title"), Is.EqualTo("Captured Title"));
        }

        [Test]
        public void GetString_FieldMissing_ReturnsNull()
        {
            var sut = new QueryResultRow(new Dictionary<string, object?>());

            Assert.That(sut.GetString("title"), Is.Null);
        }

        [Test]
        public void GetInt64_FieldPresent_ReturnsValue()
        {
            var sut = new QueryResultRow(new Dictionary<string, object?> { ["action_count"] = 42L });

            Assert.That(sut.GetInt64("action_count"), Is.EqualTo(42L));
        }

        [Test]
        public void GetFloat64_FieldPresent_ReturnsValue()
        {
            var sut = new QueryResultRow(new Dictionary<string, object?> { ["duration"] = 12.5 });

            Assert.That(sut.GetFloat64("duration"), Is.EqualTo(12.5));
        }

        [Test]
        public void GetBool_FieldPresent_ReturnsValue()
        {
            var sut = new QueryResultRow(new Dictionary<string, object?> { ["run_as_automated_test"] = true });

            Assert.That(sut.GetBool("run_as_automated_test"), Is.True);
        }

        [Test]
        public void GetTimestamp_FieldPresent_ReturnsUtcDateTime()
        {
            var expected = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            var sut = new QueryResultRow(new Dictionary<string, object?> { ["capture_date_time"] = expected });

            var actual = sut.GetTimestamp("capture_date_time");

            Assert.That(actual, Is.Not.Null);
            Assert.That(actual!.Value.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(actual.Value, Is.EqualTo(expected));
        }

        [Test]
        public void GetTimestamp_FieldMissing_ReturnsNull()
        {
            var sut = new QueryResultRow(new Dictionary<string, object?>());

            Assert.That(sut.GetTimestamp("capture_date_time"), Is.Null);
        }
    }
}
