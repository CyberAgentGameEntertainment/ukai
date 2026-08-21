// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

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

    }
}
