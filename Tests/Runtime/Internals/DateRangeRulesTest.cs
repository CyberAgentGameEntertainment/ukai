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
        // Arbitrary fixed value: today is a caller-supplied parameter, not the ambient clock, so any
        // fixed date exercises the same code path -- this one is just unremarkable (no boundary dates).
        private static readonly DateTime SomeToday = new(2026, 6, 15);

        // --- TryParseDate ---

        [TestCase("2026/01/02", 2026, 1, 2)]
        [TestCase("2026/12/31", 2026, 12, 31)]
        public void TryParseDate_CanonicalDateText_ReturnsTrueWithThatDate(string text, int year, int month, int day)
        {
            var actual = DateRangeRules.TryParseDate(text, SomeToday, out var date);

            Assert.That(actual, Is.True, "return value");
            Assert.That(date, Is.EqualTo(new DateTime(year, month, day)), "parsed date");
        }

        [TestCase("2026/8/5")]
        [TestCase(" 2026/8/5 ")]
        public void TryParseDate_SingleDigitMonthAndDayText_ReturnsTrueWithThatDate(string text)
        {
            var actual = DateRangeRules.TryParseDate(text, SomeToday, out var date);

            Assert.That(actual, Is.True, "return value");
            Assert.That(date, Is.EqualTo(new DateTime(2026, 8, 5)), "parsed date");
        }

        [TestCase("8/5")]
        [TestCase("08/05")]
        [TestCase(" 8/5 ")]
        public void TryParseDate_MonthAndDayOnlyText_ReturnsTrueWithThatDateInTheYearOfToday(string text)
        {
            var today = new DateTime(2030, 3, 4);

            var actual = DateRangeRules.TryParseDate(text, today, out var date);

            Assert.That(actual, Is.True, "return value");
            Assert.That(date, Is.EqualTo(new DateTime(today.Year, 8, 5)), "parsed date");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("2026-08-20")]
        [TestCase("2026/13/01")]
        [TestCase("13/45")]
        [TestCase("abc")]
        public void TryParseDate_UnparseableText_ReturnsFalse(string? text)
        {
            var actual = DateRangeRules.TryParseDate(text, SomeToday, out _);

            Assert.That(actual, Is.False);
        }

        [Test]
        public void TryParseDate_MonthAndDayOnlyTextThatIsNotADateInTheYearOfToday_ReturnsFalse()
        {
            var today = new DateTime(2025, 1, 1); // 2025 is not a leap year

            var actual = DateRangeRules.TryParseDate("2/29", today, out _);

            Assert.That(actual, Is.False);
        }

        [TestCase("1/2/3", 1, 2, 3)]
        [TestCase("26/8/5", 26, 8, 5)]
        public void TryParseDate_YearTextWithFewerThanFourDigits_ReturnsTrueWithThatLiteralYear(string text,
            int year, int month, int day)
        {
            var actual = DateRangeRules.TryParseDate(text, SomeToday, out var date);

            Assert.That(actual, Is.True, "return value");
            Assert.That(date, Is.EqualTo(new DateTime(year, month, day)), "parsed date");
        }

        // --- IsBlankOrValidDate ---

        [TestCase(null)]
        [TestCase("")]
        [TestCase("2026/01/02")]
        [TestCase("2026/8/5")]
        [TestCase("8/5")]
        public void IsBlankOrValidDate_BlankOrParseableText_ReturnsTrue(string? text)
        {
            var actual = DateRangeRules.IsBlankOrValidDate(text, SomeToday);

            Assert.That(actual, Is.True);
        }

        [TestCase("   ")]
        [TestCase("2026-01-02")]
        [TestCase("abc")]
        public void IsBlankOrValidDate_NonBlankUnparseableText_ReturnsFalse(string text)
        {
            var actual = DateRangeRules.IsBlankOrValidDate(text, SomeToday);

            Assert.That(actual, Is.False);
        }

        // --- IsValidRange ---

        [TestCase("2026/01/02", "2026/01/02")]
        [TestCase("2026/01/02", "2026/01/03")]
        [TestCase("8/5", "8/6")]
        public void IsValidRange_FromIsNotAfterTo_ReturnsTrue(string fromText, string toText)
        {
            var actual = DateRangeRules.IsValidRange(fromText, toText, SomeToday);

            Assert.That(actual, Is.True);
        }

        [Test]
        public void IsValidRange_FromIsAfterTo_ReturnsFalse()
        {
            var actual = DateRangeRules.IsValidRange("2026/01/03", "2026/01/02", SomeToday);

            Assert.That(actual, Is.False);
        }

        [TestCase("", "")]
        [TestCase("", "2026/01/02")]
        [TestCase("2026/01/02", "")]
        public void IsValidRange_BlankBound_ReturnsTrue(string fromText, string toText)
        {
            var actual = DateRangeRules.IsValidRange(fromText, toText, SomeToday);

            Assert.That(actual, Is.True);
        }

        [TestCase("abc", "2026/01/02")]
        [TestCase("   ", "2026/01/02")]
        public void IsValidRange_EitherDateIsNonBlankAndUnparseable_ReturnsFalse(string fromText, string toText)
        {
            var actual = DateRangeRules.IsValidRange(fromText, toText, SomeToday);

            Assert.That(actual, Is.False);
        }
    }
}
