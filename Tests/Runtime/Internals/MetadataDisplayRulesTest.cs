// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Globalization;
using System.Threading;
using NUnit.Framework;

namespace Ukai.Internals
{
    [TestFixture]
    public class MetadataDisplayRulesTest
    {
        private CultureInfo? _originalCulture;

        [TearDown]
        public void TearDown()
        {
            if (_originalCulture != null)
            {
                Thread.CurrentThread.CurrentCulture = _originalCulture;
                _originalCulture = null;
            }
        }

        // --- FormatCaptureDateTime ---

        [Test]
        [Category("Acceptance")]
        public void FormatCaptureDateTime_DefaultDateTime_ReturnsEmptyString()
        {
            var actual = MetadataDisplayRules.FormatCaptureDateTime(default);

            Assert.That(actual, Is.EqualTo(string.Empty));
        }

        [Test]
        [Category("Acceptance")]
        public void FormatCaptureDateTime_SpecifiedDateTime_ReturnsFormattedDateTimeString()
        {
            var captureDateTime = new DateTime(2026, 1, 2, 3, 4, 5);

            var actual = MetadataDisplayRules.FormatCaptureDateTime(captureDateTime);

            Assert.That(actual, Is.EqualTo("2026-01-02 03:04:05"));
        }

        [Test]
        public void FormatCaptureDateTime_OneTickAfterDefaultDateTime_ReturnsFormattedDateTimeString()
        {
            var captureDateTime = default(DateTime).AddTicks(1);

            var actual = MetadataDisplayRules.FormatCaptureDateTime(captureDateTime);

            Assert.That(actual, Is.EqualTo("0001-01-01 00:00:00"));
        }

        [Test]
        [Category("Acceptance")]
        public void FormatCaptureDateTime_UnderNonGregorianCurrentCulture_ReturnsGregorianFormattedDateTimeString()
        {
            _originalCulture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("th-TH");
            var captureDateTime = new DateTime(2026, 1, 2, 3, 4, 5);
            // th-TH's default calendar is Buddhist (year = Gregorian + 543); guard against a runtime
            // whose th-TH data unexpectedly falls back to Gregorian, which would make this test pass
            // vacuously regardless of whether FormatCaptureDateTime actually forces the Gregorian calendar.
            Assume.That(captureDateTime.ToString("yyyy"), Is.Not.EqualTo("2026"),
                "th-TH must use a non-Gregorian (Buddhist) calendar year for this test to be meaningful");

            var actual = MetadataDisplayRules.FormatCaptureDateTime(captureDateTime);

            Assert.That(actual, Is.EqualTo("2026-01-02 03:04:05"));
        }
    }
}
