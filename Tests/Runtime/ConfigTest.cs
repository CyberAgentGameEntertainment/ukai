// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI.Paginators;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using UnityEngine;
using UnityEngine.UI;
using VYaml.Serialization;

namespace Ukai
{
    [TestFixture]
    public class ConfigTest
    {
        private static Config CreateSystemUnderTest()
        {
            return new Config
            {
                FilePath = PathHelper.CreateTemporaryFilePath("yaml"),
            };
        }

        // --- Constructor defaults ---

        [Test]
        public void Constructor_OutputPathDefault_IsTimestampedYamlUnderYamlDirectory()
        {
            var sut = new Config();

            var expectedDirectory = Path.Combine(Application.persistentDataPath, "Ukai", "MyDevice");
            Assert.That(Path.GetDirectoryName(sut.OutputPath), Is.EqualTo(expectedDirectory), "directory");
            Assert.That(Path.GetExtension(sut.OutputPath), Is.EqualTo(".yaml"), "extension");
            Assert.That(Path.GetFileNameWithoutExtension(sut.OutputPath), Does.Match(@"^\d{17}$"), "filename");
        }

        [Test]
        public void Constructor_DirectoryPathDefault_IsYamlDirectory()
        {
            var sut = new Config();

            var expected = Path.Combine(Application.persistentDataPath, "Ukai", "MyDevice");
            Assert.That(sut.DirectoryPath, Is.EqualTo(expected));
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public void Constructor_PaginatorPoolDefault_RentsScrollRectPaginatorForScrollRect()
        {
            var sut = new Config();
            var scrollRect = new GameObject().AddComponent<ScrollRect>();
            scrollRect.content = new GameObject().AddComponent<RectTransform>();

            var actual = sut.PaginatorPool.Rent(scrollRect);

            Assert.That(actual, Is.TypeOf<UguiScrollRectPaginator>());
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public void Constructor_PaginatorPoolDefault_RentsScrollbarPaginatorForScrollbar()
        {
            var sut = new Config();
            var scrollbar = new GameObject().AddComponent<Scrollbar>();

            var actual = sut.PaginatorPool.Rent(scrollbar);

            Assert.That(actual, Is.TypeOf<UguiScrollbarPaginator>());
        }

        [Test]
        [CreateScene]
        public void Constructor_PaginatorPoolDefault_CannotRentForUnregisteredComponent()
        {
            var sut = new Config();
            var button = new GameObject().AddComponent<Button>();

            var actual = sut.PaginatorPool.CanRent(button);

            Assert.That(actual, Is.False);
        }

        [Test]
        public void FilePath_SetValue_OutputPathReturnsSameValue()
        {
            var sut = new Config();
            var path = PathHelper.CreateTemporaryFilePath("yaml");

            sut.FilePath = path;

            Assert.That(sut.OutputPath, Is.EqualTo(path));
        }

        [Test]
        public void MetadataPath_AfterFilePathChanged_FollowsFilePath()
        {
            var sut = new Config();
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");

            sut.FilePath = yamlPath;

            var expectedMeta = Path.Combine(
                Path.GetDirectoryName(yamlPath)!,
                Path.GetFileNameWithoutExtension(yamlPath) + ".meta");
            Assert.That(sut.MetadataPath, Is.EqualTo(expectedMeta));
        }

        [Test]
        public void ScreenshotDirectory_AfterFilePathChanged_FollowsFilePath()
        {
            var sut = new Config();
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");

            sut.FilePath = yamlPath;

            var expected = Path.Combine(
                Path.GetDirectoryName(yamlPath)!,
                Path.GetFileNameWithoutExtension(yamlPath));
            Assert.That(sut.ScreenshotDirectory, Is.EqualTo(expected));
        }

        // --- GetOrCreateSerializerOptions ---

        [Test]
        public void GetOrCreateSerializerOptions_CalledTwice_ReturnsSameCachedInstance()
        {
            var sut = CreateSystemUnderTest();

            var first = sut.GetOrCreateSerializerOptions();
            var second = sut.GetOrCreateSerializerOptions();

            Assert.That(second, Is.SameAs(first));
        }

        [Test]
        public void GetOrCreateSerializerOptions_ConfiguresCamelCaseNaming()
        {
            var sut = CreateSystemUnderTest();
            var options = sut.GetOrCreateSerializerOptions();

            var action = new NoteAction("camelCase test")
            {
                FrameCount = 1,
                UnscaledTime = 0.5f,
            };
            var memory = YamlSerializer.Serialize(action, options);
            var yaml = Encoding.UTF8.GetString(memory.Span);

            Assert.That(yaml, Does.Contain("frameCount"));
        }

        [Test]
        [CreateScene]
        public void GetOrCreateSerializerOptions_RegistersAllReplayableTypes()
        {
            var sut = CreateSystemUnderTest();
            var options = sut.GetOrCreateSerializerOptions();

            var go = new GameObject("TestBtn");
            IReplayableAction action = new ClickAction(go, new Vector2(1f, 2f), "test");
            var memory = YamlSerializer.Serialize(action, options);
            IReplayableAction deserialized = YamlSerializer.Deserialize<IReplayableAction>(memory, options);

            Assert.That(deserialized, Is.InstanceOf<ClickAction>());
        }

        [Test]
        [CreateScene]
        public void GetOrCreateSerializerOptions_RegistryIncludesRuntimeAddedType_RoundTripSucceeds()
        {
            var sut = CreateSystemUnderTest();
            sut.ReplayableTypes.Add(typeof(FakeClickAction));

            var options = sut.GetOrCreateSerializerOptions();

            var go = new GameObject("RuntimeAddedTypeBtn");
            IReplayableAction action = new FakeClickAction(go, new Vector2(3f, 4f), "runtime added");

            var memory = YamlSerializer.Serialize(action, options);
            IReplayableAction deserialized = YamlSerializer.Deserialize<IReplayableAction>(memory, options);

            Assert.That(deserialized, Is.InstanceOf<FakeClickAction>());
        }

        // --- SerializeToString<T> / DeserializeFromString<T> ---

        [Test]
        [CreateScene]
        public void SerializeToString_InterfaceType_EmitsConcreteTypeTag()
        {
            var sut = CreateSystemUnderTest();
            var go = new GameObject("SerializeBtn");
            IReplayableAction action = new ClickAction(go, Vector2.zero, "tag test");

            var yaml = sut.SerializeToString(action);

            Assert.That(yaml, Does.StartWith("!ClickAction"));
        }

        [Test]
        public void DeserializeFromString_InterfaceType_ReturnsConcreteType()
        {
            var sut = CreateSystemUnderTest();
            var yaml = @"!ClickAction
clickTarget: !ReplayableObject
  name: Btn
  path: /Btn
clickPosition: [1, 2]
notes: deserialize test
paginator:
frameCount: 10
unscaledTime: 0.5
screenshot:
";

            IReplayableAction actual = sut.DeserializeFromString<IReplayableAction>(yaml);

            Assert.That(actual, Is.InstanceOf<ClickAction>());
        }

        [Test]
        public void RoundTrip_Vector2_EmitsFlowSequenceAndParsesBack()
        {
            var sut = CreateSystemUnderTest();
            var options = sut.GetOrCreateSerializerOptions();

            var memory = YamlSerializer.Serialize(new Vector2(1f, 2f), options);
            var yaml = Encoding.UTF8.GetString(memory.Span);
            var parsed = YamlSerializer.Deserialize<Vector2>(memory, options);

            Assert.That(yaml, Does.Contain("[1, 2]"), "serialized form");
            Assert.That(parsed, Is.EqualTo(new Vector2(1f, 2f)), "parsed value");
        }

        [Test]
        public void RoundTrip_Vector3_EmitsFlowSequenceAndParsesBack()
        {
            var sut = CreateSystemUnderTest();
            var options = sut.GetOrCreateSerializerOptions();

            var memory = YamlSerializer.Serialize(new Vector3(1f, 2f, 3f), options);
            var yaml = Encoding.UTF8.GetString(memory.Span);
            var parsed = YamlSerializer.Deserialize<Vector3>(memory, options);

            Assert.That(yaml, Does.Contain("[1, 2, 3]"), "serialized form");
            Assert.That(parsed, Is.EqualTo(new Vector3(1f, 2f, 3f)), "parsed value");
        }

        [Test]
        public void RoundTrip_Quaternion_EmitsFlowSequenceAndParsesBack()
        {
            var sut = CreateSystemUnderTest();
            var options = sut.GetOrCreateSerializerOptions();

            var original = new Quaternion(1f, 2f, 3f, 4f);
            var memory = YamlSerializer.Serialize(original, options);
            var yaml = Encoding.UTF8.GetString(memory.Span);
            var parsed = YamlSerializer.Deserialize<Quaternion>(memory, options);

            Assert.That(yaml, Does.Contain("["), "should be flow sequence");
            Assert.That(parsed.x, Is.EqualTo(original.x).Within(0.001f), "x");
            Assert.That(parsed.y, Is.EqualTo(original.y).Within(0.001f), "y");
            Assert.That(parsed.z, Is.EqualTo(original.z).Within(0.001f), "z");
            Assert.That(parsed.w, Is.EqualTo(original.w).Within(0.001f), "w");
        }

        [Test]
        public void RoundTrip_Metadata_PreservesAllFields()
        {
            var sut = CreateSystemUnderTest();

            var original = new Metadata
            {
                Title = "Test Title",
                Description = "Test Description",
                LastActiveSceneName = "SampleScene",
                ActionCount = 5,
                Duration = 10.5f,
                Uploaded = true,
            };

            var yaml = sut.SerializeToString(original);
            var deserialized = sut.DeserializeFromString<Metadata>(yaml);

            Assert.That(deserialized.Title, Is.EqualTo("Test Title"), "Title");
            Assert.That(deserialized.Description, Is.EqualTo("Test Description"), "Description");
            Assert.That(deserialized.LastActiveSceneName, Is.EqualTo("SampleScene"), "LastActiveSceneName");
            Assert.That(deserialized.ActionCount, Is.EqualTo(5), "ActionCount");
            Assert.That(deserialized.Duration, Is.EqualTo(10.5f).Within(0.001f), "Duration");
            Assert.That(deserialized.Uploaded, Is.True, "Uploaded");
        }

        [Test]
        public void DeserializeFromString_LegacyMetadataWithoutUploadedKey_UploadedIsFalse()
        {
            var sut = CreateSystemUnderTest();
            const string legacyYaml = "title: Legacy Capture\ndescription: no uploaded key\n";

            var deserialized = sut.DeserializeFromString<Metadata>(legacyYaml);

            Assert.That(deserialized.Uploaded, Is.False);
        }

        [Test]
        public void DeserializeFromString_LegacyMetadataWithUnknownKeys_LoadsRemainingFields()
        {
            var sut = CreateSystemUnderTest();
            const string legacyYaml =
                "title: Legacy Capture\ndescription: has removed keys\nexpected: This is expected\nrunAsAutomatedTest: true\nuploaded: true\n";

            var deserialized = sut.DeserializeFromString<Metadata>(legacyYaml);

            Assert.That(deserialized.Title, Is.EqualTo("Legacy Capture"), "Title");
            Assert.That(deserialized.Description, Is.EqualTo("has removed keys"), "Description");
            Assert.That(deserialized.Uploaded, Is.True, "Uploaded");
        }

        [Test]
        public void DeserializeFromString_MetadataYamlWithTags_LoadsTags()
        {
            var sut = CreateSystemUnderTest();
            const string yaml = "title: Tagged Capture\ntags:\n- regression\n- ios\n";

            var deserialized = sut.DeserializeFromString<Metadata>(yaml);

            Assert.That(deserialized.Tags, Is.EqualTo(new[] { "regression", "ios" }));
        }

        // --- GetCaptureFileName ---

        [Test]
        public void GetCaptureFileName_GivenDateTime_ReturnsTimestampFormat()
        {
            var dateTime = new DateTime(2026, 3, 4, 5, 6, 7, 89);

            var actual = Config.GetCaptureFileName(dateTime);

            Assert.That(actual, Is.EqualTo(dateTime.ToString("yyyyMMddHHmmssfff")));
        }
    }
}
