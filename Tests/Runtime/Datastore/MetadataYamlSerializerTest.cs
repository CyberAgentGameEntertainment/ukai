// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
using Ukai.ReplayableActions;

namespace Ukai.Datastore
{
    [TestFixture]
    public class MetadataYamlSerializerTest
    {
        [Test]
        public void RoundTrip_Metadata_PreservesAllFields()
        {
            var original = new Metadata
            {
                Title = "Test Title",
                Description = "Test Description",
                CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = "device-1" },
                LastActiveSceneName = "SampleScene",
                LastScreenshot = "shot.png",
                ActionCount = 5,
                Duration = 10.5f,
                Uploaded = true,
            };

            var yaml = MetadataYamlSerializer.Serialize(original);
            var deserialized = MetadataYamlSerializer.Deserialize(yaml);

            Assert.That(deserialized.Title, Is.EqualTo("Test Title"), "Title");
            Assert.That(deserialized.Description, Is.EqualTo("Test Description"), "Description");
            Assert.That(deserialized.CaptureConditions.DeviceUniqueIdentifier, Is.EqualTo("device-1"),
                "CaptureConditions.DeviceUniqueIdentifier");
            Assert.That(deserialized.LastActiveSceneName, Is.EqualTo("SampleScene"), "LastActiveSceneName");
            Assert.That(deserialized.LastScreenshot, Is.EqualTo("shot.png"), "LastScreenshot");
            Assert.That(deserialized.ActionCount, Is.EqualTo(5), "ActionCount");
            Assert.That(deserialized.Duration, Is.EqualTo(10.5f).Within(0.001f), "Duration");
            Assert.That(deserialized.Uploaded, Is.True, "Uploaded");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RoundTrip_UploadedFlag_IsPreserved(bool uploaded)
        {
            var original = new Metadata { Uploaded = uploaded };

            var yaml = MetadataYamlSerializer.Serialize(original);
            var deserialized = MetadataYamlSerializer.Deserialize(yaml);

            Assert.That(deserialized.Uploaded, Is.EqualTo(uploaded));
        }

        [Test]
        public void Deserialize_LegacyYamlWithoutUploadedKey_UploadedIsFalse()
        {
            const string legacyYaml = "title: Legacy Capture\ndescription: no uploaded key\n";

            var deserialized = MetadataYamlSerializer.Deserialize(legacyYaml);

            Assert.That(deserialized.Uploaded, Is.False);
        }

        [Test]
        public void Deserialize_YamlWithoutCaptureConditionsKey_CaptureConditionsIsNotNull()
        {
            const string yaml = "title: No conditions\n";

            var deserialized = MetadataYamlSerializer.Deserialize(yaml);

            Assert.That(deserialized.CaptureConditions, Is.Not.Null);
        }

        [Test]
        public void Deserialize_LegacyYamlWithUnknownKeys_LoadsRemainingFields()
        {
            const string legacyYaml =
                "title: Legacy Capture\ndescription: has removed keys\nexpected: This is expected\nrunAsAutomatedTest: true\nuploaded: true\n";

            var deserialized = MetadataYamlSerializer.Deserialize(legacyYaml);

            Assert.That(deserialized.Title, Is.EqualTo("Legacy Capture"), "Title");
            Assert.That(deserialized.Description, Is.EqualTo("has removed keys"), "Description");
            Assert.That(deserialized.Uploaded, Is.True, "Uploaded");
        }

        // --- Tags ---

        [Test]
        [Category("Acceptance")]
        public void RoundTrip_TagsWithValues_PreservesTags()
        {
            var original = new Metadata { Tags = new List<string> { "regression", "ios" } };

            var yaml = MetadataYamlSerializer.Serialize(original);
            var deserialized = MetadataYamlSerializer.Deserialize(yaml);

            Assert.That(deserialized.Tags, Is.EqualTo(new[] { "regression", "ios" }));
        }

        [Test]
        [Category("Acceptance")]
        public void RoundTrip_NullTags_TagsIsNull()
        {
            var original = new Metadata { Tags = null };

            var yaml = MetadataYamlSerializer.Serialize(original);
            var deserialized = MetadataYamlSerializer.Deserialize(yaml);

            Assert.That(deserialized.Tags, Is.Null);
        }

        [Test]
        public void RoundTrip_EmptyTags_TagsIsAnEmptyList()
        {
            var original = new Metadata { Tags = new List<string>() };

            var yaml = MetadataYamlSerializer.Serialize(original);
            var deserialized = MetadataYamlSerializer.Deserialize(yaml);

            Assert.That(deserialized.Tags, Is.Not.Null);
            Assert.That(deserialized.Tags, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        public void Serialize_Always_WritesTagsUnderTheTagsKey()
        {
            var original = new Metadata { Tags = new List<string> { "regression" } };

            var yaml = MetadataYamlSerializer.Serialize(original);

            Assert.That(yaml, Does.Contain("tags"));
        }

        [Test]
        [Category("Acceptance")]
        public void Deserialize_LegacyYamlWithoutTagsKey_TagsIsNull()
        {
            const string legacyYaml = "title: Legacy Capture\ndescription: no tags key\n";

            var deserialized = MetadataYamlSerializer.Deserialize(legacyYaml);

            Assert.That(deserialized.Tags, Is.Null);
        }
    }
}
