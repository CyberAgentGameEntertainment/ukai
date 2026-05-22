// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Globalization;
using System.Threading;
using NUnit.Framework;
using Ukai.Internals.Serialization;
using UnityEngine;
using UnityEngine.TestTools.Utils;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    [TestFixture]
    public class DefaultLegacyVectorScalarParserTest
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

        // --- ParseVector2 ---

        [TestCase("[1, 2]", 1f, 2f)]
        [TestCase("[100, 200]", 100f, 200f)]
        [TestCase("[-1.5, 0.0]", -1.5f, 0f)]
        [TestCase("[3.14, 2.72]", 3.14f, 2.72f)]
        public void ParseVector2_ValidInput_ReturnsExpectedVector(string raw, float expectedX, float expectedY)
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            var actual = sut.ParseVector2(raw);

            Assert.That(actual, Is.EqualTo(new Vector2(expectedX, expectedY))
                .Using(new Vector2EqualityComparer(0.001f)));
        }

        [Test]
        public void ParseVector2_WhitespaceTolerance_ReturnsExpectedVector()
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            var actual = sut.ParseVector2("[ 1 , 2 ]");

            Assert.That(actual, Is.EqualTo(new Vector2(1f, 2f))
                .Using(new Vector2EqualityComparer(0.001f)));
        }

        [Test]
        public void ParseVector2_JaJpCulture_StillReturnsExpectedVector()
        {
            _originalCulture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ja-JP");
            var sut = DefaultLegacyVectorScalarParser.Instance;

            var actual = sut.ParseVector2("[1.5, 2.5]");

            Assert.That(actual, Is.EqualTo(new Vector2(1.5f, 2.5f))
                .Using(new Vector2EqualityComparer(0.001f)));
        }

        [TestCase("[1]")]
        [TestCase("[1, 2, 3]")]
        public void ParseVector2_WrongElementCount_ThrowsYamlSerializerException(string raw)
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            Assert.That(() => sut.ParseVector2(raw), Throws.TypeOf<YamlSerializerException>());
        }

        [Test]
        public void ParseVector2_NonNumeric_ThrowsYamlSerializerException()
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            Assert.That(() => sut.ParseVector2("[abc, 2]"), Throws.TypeOf<YamlSerializerException>());
        }

        [TestCase("1, 2")]
        [TestCase("(1, 2)")]
        public void ParseVector2_MissingBrackets_ThrowsYamlSerializerException(string raw)
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            Assert.That(() => sut.ParseVector2(raw), Throws.TypeOf<YamlSerializerException>());
        }

        [Test]
        public void ParseVector2_EmptyString_ThrowsYamlSerializerException()
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            Assert.That(() => sut.ParseVector2(""), Throws.TypeOf<YamlSerializerException>());
        }

        [Test]
        public void ParseVector2_NullString_ThrowsYamlSerializerException()
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            Assert.That(() => sut.ParseVector2(null), Throws.TypeOf<YamlSerializerException>());
        }

        // --- ParseVector3 ---

        [TestCase("[1, 2, 3]", 1f, 2f, 3f)]
        [TestCase("[-1, 0, 1]", -1f, 0f, 1f)]
        [TestCase("[1.1, 2.2, 3.3]", 1.1f, 2.2f, 3.3f)]
        public void ParseVector3_ValidInput_ReturnsExpectedVector(string raw, float expectedX, float expectedY,
            float expectedZ)
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            var actual = sut.ParseVector3(raw);

            Assert.That(actual, Is.EqualTo(new Vector3(expectedX, expectedY, expectedZ))
                .Using(new Vector3EqualityComparer(0.001f)));
        }

        [TestCase("[1, 2]")]
        [TestCase("[1, 2, 3, 4]")]
        public void ParseVector3_WrongElementCount_ThrowsYamlSerializerException(string raw)
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            Assert.That(() => sut.ParseVector3(raw), Throws.TypeOf<YamlSerializerException>());
        }

        [Test]
        public void ParseVector3_NonNumeric_ThrowsYamlSerializerException()
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            Assert.That(() => sut.ParseVector3("[a, b, c]"), Throws.TypeOf<YamlSerializerException>());
        }

        // --- ParseQuaternion ---

        [Test]
        public void ParseQuaternion_IdentityInput_ReturnsIdentityQuaternion()
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            var actual = sut.ParseQuaternion("[0, 0, 0, 1]");

            Assert.That(actual, Is.EqualTo(new Quaternion(0, 0, 0, 1))
                .Using(new QuaternionEqualityComparer(0.001f)));
        }

        [Test]
        public void ParseQuaternion_ArbitraryValues_ReturnsExpectedQuaternion()
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            var actual = sut.ParseQuaternion("[1, 2, 3, 4]");

            Assert.That(actual, Is.EqualTo(new Quaternion(1, 2, 3, 4))
                .Using(new QuaternionEqualityComparer(0.001f)));
        }

        [TestCase("[1, 2, 3]")]
        [TestCase("[1, 2, 3, 4, 5]")]
        public void ParseQuaternion_WrongElementCount_ThrowsYamlSerializerException(string raw)
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            Assert.That(() => sut.ParseQuaternion(raw), Throws.TypeOf<YamlSerializerException>());
        }

        [Test]
        public void ParseQuaternion_NonNumeric_ThrowsYamlSerializerException()
        {
            var sut = DefaultLegacyVectorScalarParser.Instance;

            Assert.That(() => sut.ParseQuaternion("[a, b, c, d]"), Throws.TypeOf<YamlSerializerException>());
        }
    }
}
