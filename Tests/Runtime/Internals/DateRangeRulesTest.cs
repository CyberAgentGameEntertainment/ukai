// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using NUnit.Framework;

namespace Ukai.Internals
{
    [TestFixture]
    public class DateRangeRulesTest
    {
        // --- TryParseDate ---

        [TestCase("2026/01/02", 2026, 1, 2)]
        [TestCase("2026/12/31", 2026, 12, 31)]
        public void TryParseDate_ValidDateText_ReturnsTrueWithThatDate(string text, int year, int month, int day)
        {
            var actual = DateRangeRules.TryParseDate(text, out var date);

            Assert.That(actual, Is.True, "return value");
            Assert.That(date, Is.EqualTo(new DateTime(year, month, day)), "parsed date");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("2026-01-02")]
        [TestCase("2026/13/01")]
        [TestCase("abc")]
        public void TryParseDate_InvalidDateText_ReturnsFalse(string? text)
        {
            var actual = DateRangeRules.TryParseDate(text, out _);

            Assert.That(actual, Is.False);
        }

        // --- IsValidRange ---

        [TestCase("2026/01/02", "2026/01/02")]
        [TestCase("2026/01/02", "2026/01/03")]
        public void IsValidRange_FromIsNotAfterTo_ReturnsTrue(string fromText, string toText)
        {
            var actual = DateRangeRules.IsValidRange(fromText, toText);

            Assert.That(actual, Is.True);
        }

        [Test]
        public void IsValidRange_FromIsAfterTo_ReturnsFalse()
        {
            var actual = DateRangeRules.IsValidRange("2026/01/03", "2026/01/02");

            Assert.That(actual, Is.False);
        }

        [TestCase("", "2026/01/02")]
        [TestCase("2026/01/02", "2026-01-03")]
        [TestCase("", "")]
        public void IsValidRange_EitherDateIsInvalid_ReturnsFalse(string fromText, string toText)
        {
            var actual = DateRangeRules.IsValidRange(fromText, toText);

            Assert.That(actual, Is.False);
        }

        // --- FormatDate ---

        [TestCase(2026, 1, 2, "2026/01/02")]
        [TestCase(2026, 12, 31, "2026/12/31")]
        public void FormatDate_AnyDate_ReturnsZeroPaddedSlashSeparatedDate(int year, int month, int day,
            string expected)
        {
            var actual = DateRangeRules.FormatDate(new DateTime(year, month, day));

            Assert.That(actual, Is.EqualTo(expected));
        }
    }
}
