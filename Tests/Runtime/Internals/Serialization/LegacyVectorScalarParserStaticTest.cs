// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Globalization;
using System.Threading;
using NUnit.Framework;
using Ukai.Internals.Serialization;

namespace Ukai.Internals.Serialization
{
    [TestFixture]
    public class LegacyVectorScalarParserStaticTest
    {
        private CultureInfo _originalCulture;

        [TearDown]
        public void TearDown()
        {
            if (_originalCulture != null)
            {
                Thread.CurrentThread.CurrentCulture = _originalCulture;
                _originalCulture = null;
            }
        }

        [Test]
        public void TryParseFloats_Valid2Element_ReturnsTrueWithCount2AndCorrectValues()
        {
            Span<float> dst = stackalloc float[4];

            var result = LegacyVectorScalarParser.TryParseFloats("[1, 2]".AsSpan(), dst, out int count);

            Assert.That(result, Is.True, "return value");
            Assert.That(count, Is.EqualTo(2), "count");
            Assert.That(dst[0], Is.EqualTo(1f).Within(0.001f), "dst[0]");
            Assert.That(dst[1], Is.EqualTo(2f).Within(0.001f), "dst[1]");
        }

        [Test]
        public void TryParseFloats_Valid3Element_ReturnsTrueWithCount3()
        {
            Span<float> dst = stackalloc float[4];

            var result = LegacyVectorScalarParser.TryParseFloats("[1, 2, 3]".AsSpan(), dst, out int count);

            Assert.That(result, Is.True, "return value");
            Assert.That(count, Is.EqualTo(3), "count");
        }

        [Test]
        public void TryParseFloats_Valid4Element_ReturnsTrueWithCount4()
        {
            Span<float> dst = stackalloc float[4];

            var result = LegacyVectorScalarParser.TryParseFloats("[0, 0, 0, 1]".AsSpan(), dst, out int count);

            Assert.That(result, Is.True, "return value");
            Assert.That(count, Is.EqualTo(4), "count");
        }

        [Test]
        public void TryParseFloats_TokenCountExceedsDstSize_ReturnsFalse()
        {
            Span<float> dst = stackalloc float[2];

            var result = LegacyVectorScalarParser.TryParseFloats("[1, 2, 3]".AsSpan(), dst, out int _);

            Assert.That(result, Is.False);
        }

        [Test]
        public void TryParseFloats_NonNumeric_ReturnsFalse()
        {
            Span<float> dst = stackalloc float[4];

            var result = LegacyVectorScalarParser.TryParseFloats("[a, b]".AsSpan(), dst, out int _);

            Assert.That(result, Is.False);
        }

        [Test]
        public void TryParseFloats_MissingBrackets_ReturnsFalse()
        {
            Span<float> dst = stackalloc float[4];

            var result = LegacyVectorScalarParser.TryParseFloats("1, 2".AsSpan(), dst, out int _);

            Assert.That(result, Is.False);
        }

        [Test]
        public void TryParseFloats_EmptyString_ReturnsFalse()
        {
            Span<float> dst = stackalloc float[4];

            var result = LegacyVectorScalarParser.TryParseFloats("".AsSpan(), dst, out int _);

            Assert.That(result, Is.False);
        }

        [Test]
        public void TryParseFloats_JaJpCulture_ReturnsTrueWithCorrectValues()
        {
            _originalCulture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ja-JP");
            Span<float> dst = stackalloc float[4];

            var result = LegacyVectorScalarParser.TryParseFloats("[1.5, 2.5]".AsSpan(), dst, out int count);

            Assert.That(result, Is.True, "return value");
            Assert.That(count, Is.EqualTo(2), "count");
            Assert.That(dst[0], Is.EqualTo(1.5f).Within(0.001f), "dst[0]");
            Assert.That(dst[1], Is.EqualTo(2.5f).Within(0.001f), "dst[1]");
        }
    }
}
