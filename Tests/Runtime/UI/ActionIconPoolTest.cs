// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.Constraints;
using TestHelper.Statistics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Is = TestHelper.Constraints.Is;
using Random = UnityEngine.Random;

namespace Ukai.UI
{
    [TestFixture]
    public class ActionIconPoolTest
    {
        [Test]
        [CreateScene]
        public void Rent_NotExistKeyInPool_CreateDefaultIcon()
        {
            var sut = new ActionIconPool(new Config());

            var actual = sut.Rent("Foo", "Bar");
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual.name, Is.EqualTo($"ActionIcon__Foo__Bar"));
        }

        [Test]
        [CreateScene]
        public void Rent_NotExistKeyInPool_OmitKey2_CreateDefaultIcon([Values(null, "")] string? key2)
        {
            var sut = new ActionIconPool(new Config());

            var actual = sut.Rent("Foo", key2);
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual.name, Is.EqualTo($"ActionIcon__Foo"));
        }

        [Test]
        [CreateScene]
        public void Rent_Key1IsNullOrEmpty_ThrowsException([Values(null, "")] string? key1)
        {
            var sut = new ActionIconPool(new Config());

            Assert.That(() => sut.Rent(key1!), Throws.TypeOf<ArgumentNullException>()
                .And.Message.EqualTo("Primary key cannot be null or empty.\nParameter name: key1"));
        }

        [Test]
        [CreateScene]
        public void Rent_PoolIsEmpty_CreateAnotherInstance()
        {
            var sut = new ActionIconPool(new Config());

            var notReturned = sut.Rent("Foo", "Bar");

            var actual = sut.Rent("Foo", "Bar");
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual.name, Is.EqualTo($"ActionIcon__Foo__Bar"));
            Assert.That(actual, Is.Not.SameAs(notReturned));
        }

        [Test]
        [CreateScene]
        public void Rent_ExistInPool_ReturnsFromPool()
        {
            var sut = new ActionIconPool(new Config());

            var returned = sut.Rent("Foo", "Bar");
            sut.Return(returned);

            var actual = sut.Rent("Foo", "Bar");
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual.name, Is.EqualTo($"ActionIcon__Foo__Bar"));
            Assert.That(actual, Is.SameAs(returned));
        }

        [TestCase("Baz", "Qux", "ActionIcon__Baz__Qux")]
        [TestCase("Baz", null, "ActionIcon__Baz")]
        [CreateScene]
        public void Rent_DefaultIconOfOtherKeyInPool_NameIsRequestedKeys(string key1, string? key2, string expected)
        {
            var sut = new ActionIconPool(new Config());
            var returned = sut.Rent("Foo", "Bar");
            sut.Return(returned);

            var actual = sut.Rent(key1, key2);
            Assert.That(actual, Is.SameAs(returned));
            Assert.That(actual.name, Is.EqualTo(expected));
        }

        [Test]
        [CreateScene]
        public async Task Return_ExistKey_NotDestroy()
        {
            var sut = new ActionIconPool(new Config());

            var returned = sut.Rent("Foo", "Bar");
            sut.Return(returned);

            await Awaitable.NextFrameAsync();
            Assert.That(returned, Is.Not.Destroyed());

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        [CreateScene]
        public void Rent_DefaultIconInPoolAndCustomIconProvided_ReturnsCustomIcon([Values(null, "Bar")] string? key2)
        {
            var expected = new GameObject("CustomIcon");
            var customIcons = new Dictionary<string, GameObject> { ["Custom"] = expected };
            var config = new Config { GetCustomIcon = (key1, _) => customIcons.GetValueOrDefault(key1) };
            var sut = new ActionIconPool(config);
            sut.Return(sut.Rent("Default", key2));

            var actual = sut.Rent("Custom", key2);
            Assert.That(actual.Icon, Is.SameAs(expected));
        }

        [Test]
        [CreateScene]
        public void Rent_CustomIconProvided_ReturnsCustomIcon([Values(null, "Bar")] string? key2)
        {
            var expected = new GameObject("CustomIcon");
            var config = new Config { GetCustomIcon = (_, _) => expected };
            var sut = new ActionIconPool(config);

            var actual = sut.Rent("Custom", key2);
            Assert.That(actual.Icon, Is.SameAs(expected));
        }

        [Test]
        [CreateScene]
        public void Rent_SameKeyWithoutCustomIconTwice_CallsGetCustomIconOnce()
        {
            var spyCallCount = 0;
            var config = new Config
            {
                GetCustomIcon = (_, _) =>
                {
                    spyCallCount++;
                    return null;
                }
            };
            var sut = new ActionIconPool(config);
            sut.Return(sut.Rent("Default", "Bar"));

            sut.Rent("Default", "Bar");
            Assert.That(spyCallCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene]
        public void Rent_KeysJoinedSameAsKeyWithoutCustomIcon_ReturnsCustomIcon()
        {
            var expected = new GameObject("CustomIcon");
            var customIcons = new Dictionary<string, GameObject> { ["Bar__Baz"] = expected };
            var config = new Config { GetCustomIcon = (_, key2) => customIcons.GetValueOrDefault(key2!) };
            var sut = new ActionIconPool(config);
            sut.Rent("Foo__Bar", "Baz");

            var actual = sut.Rent("Foo", "Bar__Baz");
            Assert.That(actual.Icon, Is.SameAs(expected));
        }

        [Test]
        [CreateScene]
        public void Rent_KeysJoinedSameAsPooledCustomIcon_ReturnsOwnCustomIcon()
        {
            var config = new Config { GetCustomIcon = (key1, key2) => new GameObject($"CustomIcon_{key1}_{key2}") };
            var sut = new ActionIconPool(config);
            sut.Return(sut.Rent("Foo__Bar", "Baz"));

            var actual = sut.Rent("Foo", "Bar__Baz");
            Assert.That(actual.Icon!.name, Is.EqualTo("CustomIcon_Foo_Bar__Baz"));
        }

        [Test]
        [CreateScene]
        public void Rent_Key2IsEmpty_CallsGetCustomIconWithNullKey2()
        {
            var spyKey2 = "not called";
            var config = new Config
            {
                GetCustomIcon = (_, key2) =>
                {
                    spyKey2 = key2;
                    return null;
                }
            };
            var sut = new ActionIconPool(config);

            sut.Rent("Foo", string.Empty);
            Assert.That(spyKey2, Is.Null);
        }

        [Test]
        [CreateScene]
        public void Rent_SameKeyCustomIconInPool_ReturnsPooledInstance()
        {
            var config = new Config { GetCustomIcon = (_, _) => new GameObject("CustomIcon") };
            var sut = new ActionIconPool(config);
            var returned = sut.Rent("Custom", "Bar");
            sut.Return(returned);

            var actual = sut.Rent("Custom", "Bar");
            Assert.That(actual, Is.SameAs(returned));
        }

        [TestCase("Other", "Bar")]
        [TestCase("Custom", "Baz")]
        [TestCase("Custom", null)]
        [CreateScene]
        public void Rent_OtherKeyCustomIconInPool_ReturnsOwnCustomIcon(string otherKey1, string? otherKey2)
        {
            var config = new Config { GetCustomIcon = (key1, key2) => new GameObject($"CustomIcon_{key1}_{key2}") };
            var sut = new ActionIconPool(config);
            sut.Return(sut.Rent(otherKey1, otherKey2));

            var actual = sut.Rent("Custom", "Bar");
            Assert.That(actual.Icon!.name, Is.EqualTo("CustomIcon_Custom_Bar"));
        }

        [Test]
        [CreateScene]
        public void Rent_CustomIconInPoolAndRequestedKeyHasNoCustomIcon_ReturnsDefaultIcon()
        {
            var customIcons = new Dictionary<string, GameObject> { ["Custom"] = new("CustomIcon") };
            var config = new Config { GetCustomIcon = (key1, _) => customIcons.GetValueOrDefault(key1) };
            var sut = new ActionIconPool(config);
            sut.Return(sut.Rent("Custom", "Bar"));

            var actual = sut.Rent("Default", "Bar");
            Assert.That(actual.Icon!.name, Is.EqualTo("ActionIconDefault(Clone)"));
        }

        #region Internal Methods Tests

        private static string CreateRandomString(int minimumLength, int maximumLength)
        {
            const string Chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            var length = Random.Range(minimumLength, maximumLength + 1);
            var charArray = new char[length];
            for (var i = 0; i < length; i++)
            {
                charArray[i] = Chars[Random.Range(0, Chars.Length)];
            }

            return new string(charArray);
        }

        private static Color CreateRandomDefaultIconColor()
        {
            var sut = new ActionIconPool(new Config());
            var key1 = CreateRandomString(1, 10);
            var key2 = CreateRandomString(0, 10);
            var actionIcon = sut.Rent(key1, key2);
            return actionIcon.Icon!.GetComponent<Image>().color;
        }

        private static float GetHue()
        {
            var color = CreateRandomDefaultIconColor();
            Color.RGBToHSV(color, out var h, out _, out _);
            return h;
        }

        private static float GetSaturation()
        {
            var color = CreateRandomDefaultIconColor();
            Color.RGBToHSV(color, out _, out var s, out _);
            return s;
        }

        [Test]
        [CreateScene]
        public void CreateDefaultIcon_RandomKey1_RandomHue()
        {
            var sampleSpace = Experiment.Run(
                GetHue,
                1 << 10); // 1024 times

            Assert.That(sampleSpace.Max, Is.EqualTo(0.95f).Within(0.01f), "Max hue should be close to 0.95");
            Assert.That(sampleSpace.Min, Is.EqualTo(0.05f).Within(0.01f), "Min hue should be close to 0.05");
            // Note: excludes red

            var statistics = new DescriptiveStatistics<float>(0f, 1f, 0.02f);
            statistics.Calculate(sampleSpace);
            Debug.Log(statistics.GetSummary()); // Write to console
        }

        [Test]
        [CreateScene]
        public void CreateDefaultIcon_RandomKey2_RandomSaturation()
        {
            var sampleSpace = Experiment.Run(
                GetSaturation,
                1 << 10); // 1024 times

            Assert.That(sampleSpace.Max, Is.EqualTo(1f).Within(0.01f), "Max saturation should be close to 1.0");
            Assert.That(sampleSpace.Min, Is.EqualTo(0.2f).Within(0.01f), "Min saturation should be close to 0.2");

            var statistics = new DescriptiveStatistics<float>(0.2f, 1f, 0.01f);
            statistics.Calculate(sampleSpace);
            Debug.Log(statistics.GetSummary()); // Write to console
        }

        [Test]
        [CreateScene]
        public void CreateDefaultIcon_SameKey_ReturnsSameColor([Values(null, "", "Bar")] string? key2)
        {
            var sut = new ActionIconPool(new Config());

            var expected = sut.Rent("Foo", key2);
            var actual = sut.Rent("Foo", key2);
            Assert.That(actual.Icon!.GetComponent<Image>().color,
                Is.EqualTo(expected.Icon!.GetComponent<Image>().color));
        }

        [Test]
        [CreateScene]
        public void CreateDefaultIcon_SpecifyKey2_TextIsFirstTwoLettersFromKey2()
        {
            var sut = new ActionIconPool(new Config());

            var actionIcon = sut.Rent("Foo", "Bar");
            var actual = actionIcon.GetComponentInChildren<Text>().text;
            Assert.That(actual, Is.EqualTo("Ba"));
        }

        [Test]
        [CreateScene]
        public void CreateDefaultIcon_SpecifyKey2UnderTwoCharacters_TextIsKey2()
        {
            var sut = new ActionIconPool(new Config());

            var actionIcon = sut.Rent("Foo", "B");
            var actual = actionIcon.GetComponentInChildren<Text>().text;
            Assert.That(actual, Is.EqualTo("B"));
        }

        [Test]
        [CreateScene]
        public void CreateDefaultIcon_OmitKey2_TextIsFirstTwoLettersFromKey1([Values(null, "")] string? key2)
        {
            var sut = new ActionIconPool(new Config());

            var actionIcon = sut.Rent("Foo", key2);
            var actual = actionIcon.GetComponentInChildren<Text>().text;
            Assert.That(actual, Is.EqualTo("Fo"));
        }

        [Test]
        [CreateScene]
        public void CreateDefaultIcon_OmitKey2AndKey1UnderTwoCharacters_TextIsKey1([Values(null, "")] string? key2)
        {
            var sut = new ActionIconPool(new Config());

            var actionIcon = sut.Rent("F", key2);
            var actual = actionIcon.GetComponentInChildren<Text>().text;
            Assert.That(actual, Is.EqualTo("F"));
        }

        #endregion
    }
}
