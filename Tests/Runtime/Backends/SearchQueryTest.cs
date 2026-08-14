// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using NUnit.Framework;

namespace Ukai.Backends
{
    [TestFixture]
    public class SearchQueryTest
    {
        [Test]
        public void Constructor_NullText_TextIsEmptyString()
        {
            var sut = new SearchQuery(text: null);

            Assert.That(sut.Text, Is.EqualTo(string.Empty));
        }

        [Test]
        public void Constructor_NonEmptyText_TextIsThatValue()
        {
            var sut = new SearchQuery(text: "keyword");

            Assert.That(sut.Text, Is.EqualTo("keyword"));
        }

        [TestCase(null)]
        [TestCase("")]
        public void Constructor_NullOrEmptyDeviceUniqueIdentifier_DeviceUniqueIdentifierIsNull(
            string? deviceUniqueIdentifier)
        {
            var sut = new SearchQuery(deviceUniqueIdentifier: deviceUniqueIdentifier);

            Assert.That(sut.DeviceUniqueIdentifier, Is.Null);
        }

        [Test]
        public void Constructor_NonEmptyDeviceUniqueIdentifier_DeviceUniqueIdentifierIsThatValue()
        {
            var sut = new SearchQuery(deviceUniqueIdentifier: "device-1");

            Assert.That(sut.DeviceUniqueIdentifier, Is.EqualTo("device-1"));
        }

        [Test]
        [Category("Acceptance")]
        public void Constructor_NullTags_TagsIsEmptyList()
        {
            var sut = new SearchQuery(tags: null);

            Assert.That(sut.Tags, Is.Empty);
        }

        [Test]
        public void Constructor_TagsWithSurroundingWhitespace_TagsContainsTrimmedEntries()
        {
            var sut = new SearchQuery(tags: new[] { " regression ", "\tios\n" });

            Assert.That(sut.Tags, Is.EqualTo(new[] { "regression", "ios" }));
        }

        [Test]
        public void Constructor_TagsWithBlankEntries_TagsExcludesThoseEntries()
        {
            var sut = new SearchQuery(tags: new[] { null, "", "   ", "kept" });

            Assert.That(sut.Tags, Is.EqualTo(new[] { "kept" }));
        }

        [Test]
        public void Constructor_TagsWithDuplicateEntries_TagsContainsEachValueOnce()
        {
            var sut = new SearchQuery(tags: new[] { "regression", "regression" });

            Assert.That(sut.Tags.Count, Is.EqualTo(1));
        }

        [Test]
        public void Constructor_TagsDifferingOnlyInCase_TagsContainsBothEntries()
        {
            var sut = new SearchQuery(tags: new[] { "Regression", "regression" });

            Assert.That(sut.Tags, Does.Contain("Regression"));
            Assert.That(sut.Tags, Does.Contain("regression"));
        }

        [Test]
        [Category("Acceptance")]
        public void Constructor_NoDateRange_FromAndToAreNull()
        {
            var sut = new SearchQuery();

            Assert.That(sut.From, Is.Null, "From");
            Assert.That(sut.To, Is.Null, "To");
        }

        [Test]
        [Category("Acceptance")]
        public void Constructor_DateRangeWithTimeOfDay_FromAndToAreTruncatedToTheirDates()
        {
            var sut = new SearchQuery(from: new DateTime(2026, 1, 2, 3, 4, 5),
                to: new DateTime(2026, 1, 3, 23, 59, 59));

            Assert.That(sut.From, Is.EqualTo(new DateTime(2026, 1, 2)), "From");
            Assert.That(sut.To, Is.EqualTo(new DateTime(2026, 1, 3)), "To");
        }
    }
}
