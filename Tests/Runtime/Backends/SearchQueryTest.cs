// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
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

        // --- Parse ---

        [TestCase(null)]
        [TestCase("")]
        public void Parse_NullOrEmptyQuery_NoCriterionIsSet(string? query)
        {
            var sut = SearchQuery.Parse(query);

            Assert.That(sut.Text, Is.Empty, "Text");
            Assert.That(sut.DeviceUniqueIdentifier, Is.Null, "DeviceUniqueIdentifier");
            Assert.That(sut.Tags, Is.Empty, "Tags");
            Assert.That(sut.From, Is.Null, "From");
            Assert.That(sut.To, Is.Null, "To");
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_FromToken_FromIsThatDate()
        {
            var sut = SearchQuery.Parse("from:2026/01/02");

            Assert.That(sut.From, Is.EqualTo(new DateTime(2026, 1, 2)));
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_ToToken_ToIsThatDate()
        {
            var sut = SearchQuery.Parse("to:2026/01/03");

            Assert.That(sut.To, Is.EqualTo(new DateTime(2026, 1, 3)));
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_FromTokenWithEmptyValue_FromIsNull()
        {
            var sut = SearchQuery.Parse("from:");

            Assert.That(sut.From, Is.Null);
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_ToTokenWithEmptyValue_ToIsNull()
        {
            var sut = SearchQuery.Parse("to:");

            Assert.That(sut.To, Is.Null);
        }

        [TestCase("from:2026-01-02")]
        [TestCase("to:2026/13/45")]
        [Category("Acceptance")]
        public void Parse_DateTokenWithUnparseableValue_ThrowsArgumentException(string token)
        {
            Assert.Throws<ArgumentException>(() => SearchQuery.Parse(token));
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_DeviceToken_DeviceUniqueIdentifierIsThatValue()
        {
            var sut = SearchQuery.Parse("device:device-1");

            Assert.That(sut.DeviceUniqueIdentifier, Is.EqualTo("device-1"));
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_DeviceTokenWithEmptyValue_DeviceUniqueIdentifierIsNull()
        {
            var sut = SearchQuery.Parse("device:");

            Assert.That(sut.DeviceUniqueIdentifier, Is.Null);
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_MultipleTagTokens_TagsContainsEveryValue()
        {
            var sut = SearchQuery.Parse("tag:alpha tag:beta");

            Assert.That(sut.Tags, Is.EqualTo(new[] { "alpha", "beta" }));
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_QuotedTagValueContainingASpace_TagIsThatValueWithoutTheQuotes()
        {
            var sut = SearchQuery.Parse("tag:\"foo bar\"");

            Assert.That(sut.Tags, Is.EqualTo(new[] { "foo bar" }));
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_TagValueContainingAColon_TagIsEverythingAfterTheFirstColon()
        {
            var sut = SearchQuery.Parse("tag:a:b");

            Assert.That(sut.Tags, Is.EqualTo(new[] { "a:b" }));
        }

        [TestCase("alpha beta")]
        [TestCase("alpha   beta")]
        [Category("Acceptance")]
        public void Parse_BareTokens_TextJoinsThemWithASingleSpace(string query)
        {
            var sut = SearchQuery.Parse(query);

            Assert.That(sut.Text, Is.EqualTo("alpha beta"));
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_TokenStartingWithADoubleQuote_TextIsThatTokenUnquotedAndNoDateBoundIsSet()
        {
            var sut = SearchQuery.Parse("\"from:2026/01/01\"");

            Assert.That(sut.Text, Is.EqualTo("from:2026/01/01"), "Text");
            Assert.That(sut.From, Is.Null, "From");
            Assert.That(sut.To, Is.Null, "To");
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_UnknownKeyToken_TextIsThatTokenVerbatim()
        {
            var sut = SearchQuery.Parse("foo:bar");

            Assert.That(sut.Text, Is.EqualTo("foo:bar"));
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_DuplicateKeyedTokens_EachCriterionIsItsLastValue()
        {
            var sut = SearchQuery.Parse(
                "from:2026/01/01 from:2026/01/02 to:2026/01/03 to:2026/01/04 device:device-1 device:device-2");

            Assert.That(sut.From, Is.EqualTo(new DateTime(2026, 1, 2)), "From");
            Assert.That(sut.To, Is.EqualTo(new DateTime(2026, 1, 4)), "To");
            Assert.That(sut.DeviceUniqueIdentifier, Is.EqualTo("device-2"), "DeviceUniqueIdentifier");
        }

        [Test]
        [Category("Acceptance")]
        public void Parse_EveryKeyedTokenAndBareText_AllCriteriaArePopulated()
        {
            var sut = SearchQuery.Parse("from:2026/01/02 to:2026/01/03 device:device-1 tag:regression tag:ios keyword");

            Assert.That(sut.From, Is.EqualTo(new DateTime(2026, 1, 2)), "From");
            Assert.That(sut.To, Is.EqualTo(new DateTime(2026, 1, 3)), "To");
            Assert.That(sut.DeviceUniqueIdentifier, Is.EqualTo("device-1"), "DeviceUniqueIdentifier");
            Assert.That(sut.Tags, Is.EqualTo(new[] { "regression", "ios" }), "Tags");
            Assert.That(sut.Text, Is.EqualTo("keyword"), "Text");
        }

        [Test]
        public void Parse_DateTokensWithSingleDigitMonthAndDay_TheBoundsAreThoseDates()
        {
            var sut = SearchQuery.Parse("from:2026/8/5 to:2026/9/6", new DateTime(2020, 1, 1));

            Assert.That(sut.From, Is.EqualTo(new DateTime(2026, 8, 5)), "From");
            Assert.That(sut.To, Is.EqualTo(new DateTime(2026, 9, 6)), "To");
        }

        [Test]
        public void Parse_DateTokensWithMonthAndDayOnly_TheBoundsAreThoseDatesInTheYearOfToday()
        {
            var today = new DateTime(2030, 3, 4);

            var sut = SearchQuery.Parse("from:8/5 to:9/6", today);

            Assert.That(sut.From, Is.EqualTo(new DateTime(today.Year, 8, 5)), "From");
            Assert.That(sut.To, Is.EqualTo(new DateTime(today.Year, 9, 6)), "To");
        }

        [Test]
        public void Parse_MonthAndDayOnlyDateTokenWithNoTodaySupplied_TheBoundIsThatDateInTheCurrentYear()
        {
            // "1/1" rather than today's own month/day: this must stay parseable regardless of which
            // day the test happens to run on (e.g. avoiding Feb 29 in a non-leap year).
            var sut = SearchQuery.Parse("from:1/1");

            Assert.That(sut.From, Is.EqualTo(new DateTime(DateTime.Today.Year, 1, 1)));
        }

        // --- IsSearchable ---

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void IsSearchable_BlankQuery_ReturnsFalse(string? query)
        {
            var actual = SearchQuery.IsSearchable(query, new DateTime(2026, 6, 15));

            Assert.That(actual, Is.False);
        }

        [TestCase("from:2026-01-02")]
        [TestCase("to:2026/13/45")]
        [TestCase("login from:abc")]
        public void IsSearchable_QueryWithANonEmptyUnparseableDateTokenValue_ReturnsFalse(string query)
        {
            var actual = SearchQuery.IsSearchable(query, new DateTime(2026, 6, 15));

            Assert.That(actual, Is.False);
        }

        [TestCase("login")]
        [TestCase("from:2026/01/02")]
        [TestCase("from:8/5 login")]
        [TestCase("from:")]
        [TestCase("to:")]
        public void IsSearchable_NonBlankQueryWithNoUnparseableDateTokenValue_ReturnsTrue(string query)
        {
            var actual = SearchQuery.IsSearchable(query, new DateTime(2026, 6, 15));

            Assert.That(actual, Is.True);
        }

        // --- WithDefaultDateRange ---

        [Test]
        public void WithDefaultDateRange_NoDateBounds_BothBoundsAreToday()
        {
            var sut = new SearchQuery("keyword");
            var today = new DateTime(2026, 6, 15);

            var result = sut.WithDefaultDateRange(today);

            Assert.That(result.From, Is.EqualTo(today), "From");
            Assert.That(result.To, Is.EqualTo(today), "To");
        }

        [Test]
        public void WithDefaultDateRange_NoDateBounds_TheOtherCriteriaAreUnchanged()
        {
            var sut = new SearchQuery("keyword", "device-1", new[] { "regression" });

            var result = sut.WithDefaultDateRange(new DateTime(2026, 6, 15));

            Assert.That(result.Text, Is.EqualTo(sut.Text), "Text");
            Assert.That(result.DeviceUniqueIdentifier, Is.EqualTo(sut.DeviceUniqueIdentifier),
                "DeviceUniqueIdentifier");
            Assert.That(result.Tags, Is.EqualTo(sut.Tags), "Tags");
        }

        private static IEnumerable<SearchQuery> QueriesWithAtLeastOneDateBound()
        {
            yield return new SearchQuery(from: new DateTime(2026, 1, 2));
            yield return new SearchQuery(to: new DateTime(2026, 1, 3));
            yield return new SearchQuery(from: new DateTime(2026, 1, 2), to: new DateTime(2026, 1, 3));
        }

        [TestCaseSource(nameof(QueriesWithAtLeastOneDateBound))]
        public void WithDefaultDateRange_AtLeastOneDateBoundSet_ReturnsTheSameInstance(SearchQuery sut)
        {
            var result = sut.WithDefaultDateRange(new DateTime(2026, 6, 15));

            Assert.That(result, Is.SameAs(sut));
        }

        // --- ToQueryString ---

        [Test]
        [Category("Acceptance")]
        public void ToQueryString_EveryCriterionSet_EmitsFromToDeviceTagsThenText()
        {
            var sut = new SearchQuery("keyword", "device-1", new[] { "regression", "ios" },
                new DateTime(2026, 1, 2), new DateTime(2026, 1, 3));

            var result = sut.ToQueryString();

            Assert.That(result,
                Is.EqualTo("from:2026/01/02 to:2026/01/03 device:device-1 tag:regression tag:ios keyword"));
        }

        [Test]
        public void ToQueryString_NoCriterionSet_ReturnsAnEmptyString()
        {
            var sut = new SearchQuery();

            Assert.That(sut.ToQueryString(), Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        public void ToQueryString_ValueContainingWhitespace_ThatValueIsDoubleQuoted()
        {
            var sut = new SearchQuery("free text", tags: new[] { "foo bar" });

            var result = sut.ToQueryString();

            Assert.That(result, Is.EqualTo("tag:\"foo bar\" \"free text\""));
        }

        [Test]
        public void ToQueryString_OnlySomeCriteriaSet_OmitsTheUnsetTokens()
        {
            var sut = new SearchQuery(deviceUniqueIdentifier: "device-1");

            var result = sut.ToQueryString();

            Assert.That(result, Is.EqualTo("device:device-1"));
        }

        // --- Round-trip ---

        // Every value is free of quote characters, and no free text starts with a known key prefix --
        // both are known ceilings ToQueryString/Parse do not round-trip (see the plan's Known Trade-offs).
        private static IEnumerable<SearchQuery> RoundTripQueries()
        {
            yield return new SearchQuery("keyword", "device-1", new[] { "regression", "ios" },
                new DateTime(2026, 1, 2), new DateTime(2026, 1, 3));
            yield return new SearchQuery("free text", "device-1", new[] { "foo bar" },
                new DateTime(2026, 1, 2), new DateTime(2026, 1, 3));
            yield return new SearchQuery();
        }

        [TestCaseSource(nameof(RoundTripQueries))]
        [Category("Acceptance")]
        public void Parse_TheQueryStringOfAQuery_ReturnsAQueryWithTheSameCriteria(SearchQuery query)
        {
            var reparsed = SearchQuery.Parse(query.ToQueryString());

            Assert.That(reparsed.From, Is.EqualTo(query.From), "From");
            Assert.That(reparsed.To, Is.EqualTo(query.To), "To");
            Assert.That(reparsed.DeviceUniqueIdentifier, Is.EqualTo(query.DeviceUniqueIdentifier),
                "DeviceUniqueIdentifier");
            Assert.That(reparsed.Tags, Is.EqualTo(query.Tags), "Tags");
            Assert.That(reparsed.Text, Is.EqualTo(query.Text), "Text");
        }
    }
}
