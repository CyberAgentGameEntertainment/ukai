// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ukai.Internals
{
    [TestFixture]
    public class TagRulesTest
    {
        // --- NormalizeTag ---

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void NormalizeTag_BlankInput_ReturnsEmptyString(string? rawInput)
        {
            var actual = TagRules.NormalizeTag(rawInput);

            Assert.That(actual, Is.EqualTo(string.Empty));
        }

        [TestCase("tag")]
        [TestCase(" tag ")]
        [TestCase("\ttag\n")]
        public void NormalizeTag_NonBlankInput_ReturnsTrimmedValue(string rawInput)
        {
            var actual = TagRules.NormalizeTag(rawInput);

            Assert.That(actual, Is.EqualTo("tag"));
        }

        // --- Normalize ---

        private static readonly object?[] NullOrEmptyTagsSource =
        {
            null,
            Array.Empty<string?>(),
        };

        [TestCaseSource(nameof(NullOrEmptyTagsSource))]
        public void Normalize_NullOrEmptyInput_ReturnsEmptyList(IEnumerable<string?>? tags)
        {
            var actual = TagRules.Normalize(tags);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        public void Normalize_EntriesWithSurroundingWhitespace_ReturnsTrimmedEntries()
        {
            var actual = TagRules.Normalize(new[] { " tag-one ", "\ttag-two\n" });

            Assert.That(actual, Is.EqualTo(new[] { "tag-one", "tag-two" }));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Normalize_BlankEntries_DropsThoseEntries(string? entry)
        {
            var actual = TagRules.Normalize(new[] { entry, "kept-tag" });

            Assert.That(actual, Does.Not.Contain(entry));
        }

        [Test]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        public void Normalize_DuplicateEntries_RemovesDuplicates()
        {
            var actual = TagRules.Normalize(new[] { "tag-a", "tag-b", "tag-a" });

            Assert.That(actual, Has.Count.EqualTo(2));
            Assert.That(actual, Is.EquivalentTo(new[] { "tag-a", "tag-b" }));
        }

        [Test]
        public void Normalize_MultipleEntries_PreservesFirstOccurrenceOrder()
        {
            var actual = TagRules.Normalize(new[] { "tag-c", "tag-a", "tag-b" });

            Assert.That(actual, Is.EqualTo(new[] { "tag-c", "tag-a", "tag-b" }));
        }

        [Test]
        public void Normalize_EntriesDifferingOnlyInCase_KeepsBothEntries()
        {
            var actual = TagRules.Normalize(new[] { "Tag", "tag" });

            Assert.That(actual, Does.Contain("Tag"));
            Assert.That(actual, Does.Contain("tag"));
        }

        // --- FilterCandidates ---

        private static readonly object?[] NullOrEmptyCandidatesSource =
        {
            null,
            Array.Empty<string>(),
        };

        [TestCaseSource(nameof(NullOrEmptyCandidatesSource))]
        public void FilterCandidates_NullOrEmptyCandidates_ReturnsEmptyList(IReadOnlyList<string>? candidates)
        {
            var actual = TagRules.FilterCandidates(candidates, null, null);

            Assert.That(actual, Is.Empty);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void FilterCandidates_BlankCandidates_DropsThoseCandidates(string? candidate)
        {
            var actual = TagRules.FilterCandidates(new[] { candidate!, "kept-candidate" }, null, null);

            Assert.That(actual, Does.Not.Contain(candidate));
        }

        [Test]
        public void FilterCandidates_CandidateIsAnAssignedTag_ExcludesThatCandidate()
        {
            var actual = TagRules.FilterCandidates(new[] { "assigned", "other" }, new[] { "assigned" }, null);

            Assert.That(actual, Does.Not.Contain("assigned"));
        }

        [Test]
        public void FilterCandidates_CandidateDiffersOnlyInCaseFromAnAssignedTag_KeepsThatCandidate()
        {
            var actual = TagRules.FilterCandidates(new[] { "Assigned" }, new[] { "assigned" }, null);

            Assert.That(actual, Does.Contain("Assigned"));
        }

        [TestCase(null)]
        [TestCase("")]
        public void FilterCandidates_BlankFilterText_ReturnsAllRemainingCandidates(string? filterText)
        {
            var actual = TagRules.FilterCandidates(new[] { "candidate-a", "candidate-b" }, null, filterText);

            Assert.That(actual, Is.EquivalentTo(new[] { "candidate-a", "candidate-b" }));
        }

        [Test]
        public void FilterCandidates_WhitespaceOnlyFilterText_KeepsOnlyCandidatesContainingThatWhitespace()
        {
            var actual = TagRules.FilterCandidates(new[] { "has space", "nospace" }, null, " ");

            Assert.That(actual, Is.EqualTo(new[] { "has space" }));
        }

        [Test]
        public void FilterCandidates_FilterTextMatchesIgnoringCase_KeepsThoseCandidates()
        {
            var actual = TagRules.FilterCandidates(new[] { "REGRESSION" }, null, "regr");

            Assert.That(actual, Does.Contain("REGRESSION"));
        }

        [Test]
        public void FilterCandidates_FilterTextDoesNotMatch_ExcludesThoseCandidates()
        {
            var actual = TagRules.FilterCandidates(new[] { "ios", "android" }, null, "ios");

            Assert.That(actual, Does.Not.Contain("android"));
        }

        [Test]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        public void FilterCandidates_DuplicateCandidates_RemovesDuplicates()
        {
            var actual = TagRules.FilterCandidates(new[] { "dup", "dup" }, null, null);

            Assert.That(actual, Has.Count.EqualTo(1));
        }

        [Test]
        public void FilterCandidates_MixedCaseCandidates_SortsAscendingByOrdinal()
        {
            var actual = TagRules.FilterCandidates(new[] { "banana", "Apple" }, null, null);

            Assert.That(actual, Is.EqualTo(new[] { "Apple", "banana" }));
        }

        // --- CanAdd ---

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void CanAdd_BlankInput_ReturnsFalse(string? rawInput)
        {
            var actual = TagRules.CanAdd(rawInput, new[] { "assigned" });

            Assert.That(actual, Is.False);
        }

        [TestCase("assigned")]
        [TestCase(" assigned ")]
        public void CanAdd_InputMatchesAnAssignedTagAfterTrimming_ReturnsFalse(string rawInput)
        {
            var actual = TagRules.CanAdd(rawInput, new[] { "assigned" });

            Assert.That(actual, Is.False);
        }

        [TestCase("new-tag")]
        [TestCase("ASSIGNED")]
        public void CanAdd_InputDoesNotMatchAnyAssignedTag_ReturnsTrue(string rawInput)
        {
            var actual = TagRules.CanAdd(rawInput, new[] { "assigned" });

            Assert.That(actual, Is.True);
        }

        [Test]
        public void CanAdd_NullAssignedTags_ReturnsTrue()
        {
            var actual = TagRules.CanAdd("new-tag", null);

            Assert.That(actual, Is.True);
        }
    }
}
