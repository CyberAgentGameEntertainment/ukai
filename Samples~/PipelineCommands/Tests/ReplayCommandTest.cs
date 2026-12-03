// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

// Unity imports a sample under Assets/Samples/<package>/<version>/, so a namespace that follows the file location
// would change with every package version.
// ReSharper disable once CheckNamespace
namespace Ukai.PipelineCommands
{
    [TestFixture]
    public class ReplayCommandTest
    {
        // frameCount and unscaledTime 0 keep every DelayMode from waiting.
        private const string NoteActionYaml = @"---
!NoteAction
notes: null
frameCount: 0
unscaledTime: 0
screenshot: null
";

        // The click target does not exist in the empty scene created by [CreateScene].
        private const string ClickActionYaml = @"---
!ClickAction
frameCount: 0
unscaledTime: 0
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [0, 0]
";

        // GameObjectFinder rejects a timeout below 0.01 s, so 0 cannot serve as a neutral value.
        private const float FindTimeoutSeconds = 10.0f;

        private const float OtherFindTimeoutSeconds = 7.0f;

        private const float FindTimeoutSecondsToTimeOut = 1.0f;

        private static readonly string s_ukaiTemporaryDirectory =
            Path.Combine(Application.temporaryCachePath, "Ukai");

        private static async Task<Exception?> CatchReplayAsync(string yaml, DelayMode delayMode,
            float findTimeoutSeconds)
        {
            try
            {
                await ReplayCommand.ReplayAsync(yaml, delayMode, findTimeoutSeconds);
                return null;
            }
            catch (Exception e)
            {
                return e;
            }
        }

        private static string[] GetYamlFiles()
        {
            return Directory.Exists(s_ukaiTemporaryDirectory)
                ? Directory.GetFiles(s_ukaiTemporaryDirectory, "*.yaml")
                : Array.Empty<string>();
        }

        private static void DeleteUkaiTemporaryDirectory()
        {
            if (Directory.Exists(s_ukaiTemporaryDirectory))
            {
                Directory.Delete(s_ukaiTemporaryDirectory, true);
            }
        }

        private static void AssertYamlFileInUkaiTemporaryDirectory(string actual)
        {
            Assert.That(Path.GetDirectoryName(actual), Is.EqualTo(s_ukaiTemporaryDirectory), "directory");
            Assert.That(Path.GetExtension(actual), Is.EqualTo(".yaml"), "extension");
            Assert.That(File.Exists(actual), Is.True, "file exists");
        }

        private static void AssertDirectoryCreatedWithFile(string actual)
        {
            Assert.That(Directory.Exists(s_ukaiTemporaryDirectory), Is.True, "directory exists");
            Assert.That(File.Exists(actual), Is.True, "file exists");
        }

        private static void AssertDifferentExistingFiles(string first, string second)
        {
            Assert.That(second, Is.Not.EqualTo(first), "different paths");
            Assert.That(File.Exists(first), Is.True, "first file exists");
            Assert.That(File.Exists(second), Is.True, "second file exists");
        }

        private static void AssertFixedConfig(string path)
        {
            var actual = ReplayController.Instance.Config;
            Assert.That(actual.FilePath, Is.EqualTo(path), "FilePath");
            Assert.That(actual.LogException, Is.True, "LogException");
            Assert.That(actual.ShowActionSequenceWindow, Is.False, "ShowActionSequenceWindow");
        }

        private static void AssertNewClickActionYamlFileKept(string[] filesBefore)
        {
            Assert.That(GetYamlFiles(), Has.Some.Matches<string>(x =>
                Array.IndexOf(filesBefore, x) < 0 && File.ReadAllText(x) == ClickActionYaml));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            DeleteUkaiTemporaryDirectory();
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_ReturnsPathOfYamlFileInUkaiTemporaryDirectory()
        {
            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);

            AssertYamlFileInUkaiTemporaryDirectory(actual);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_WritesYamlToReturnedFile()
        {
            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);

            Assert.That(File.ReadAllText(actual), Is.EqualTo(NoteActionYaml));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayAsync_UkaiDirectoryIsMissing_CreatesDirectoryAndWritesFile()
        {
            DeleteUkaiTemporaryDirectory();

            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);

            AssertDirectoryCreatedWithFile(actual);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayAsync_CalledTwice_ReturnsDifferentPathsOfExistingFiles()
        {
            var first = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);
            var second = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);

            AssertDifferentExistingFiles(first, second);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_ReplaysReturnedFileWithFixedConfig()
        {
            var path = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);

            AssertFixedConfig(path);
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayAsync_AnyDelayMode_ReplaysWithGivenDelayMode([Values] DelayMode delayMode)
        {
            await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, FindTimeoutSeconds);

            Assert.That(ReplayController.Instance.Config.DelayMode, Is.EqualTo(delayMode));
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayAsync_AnyFindTimeoutSeconds_ReplaysWithGivenTimeoutSeconds(
            [Values(OtherFindTimeoutSeconds)] float findTimeoutSeconds)
        {
            await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, findTimeoutSeconds);

            Assert.That(ReplayController.Instance.Config.TimeoutSeconds, Is.EqualTo(findTimeoutSeconds));
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_TargetGameObjectNotFound_ThrowsTimeoutException()
        {
            var actual = await CatchReplayAsync(ClickActionYaml, DelayMode.NoDelay, FindTimeoutSecondsToTimeOut);

            Assert.That(actual, Is.TypeOf<TimeoutException>());
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_TargetGameObjectNotFound_KeepsWrittenFile()
        {
            var filesBefore = GetYamlFiles();

            await CatchReplayAsync(ClickActionYaml, DelayMode.NoDelay, FindTimeoutSecondsToTimeOut);

            AssertNewClickActionYamlFileKept(filesBefore);
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_InputsOtherThanYamlDoNotAffectReturnedPathLocation(
            [Values] DelayMode delayMode,
            [Values(FindTimeoutSeconds, OtherFindTimeoutSeconds)] float findTimeoutSeconds)
        {
            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);

            AssertYamlFileInUkaiTemporaryDirectory(actual);
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_InputsOtherThanYamlDoNotAffectWrittenContent(
            [Values] DelayMode delayMode,
            [Values(FindTimeoutSeconds, OtherFindTimeoutSeconds)] float findTimeoutSeconds)
        {
            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);

            Assert.That(File.ReadAllText(actual), Is.EqualTo(NoteActionYaml));
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_UkaiDirectoryIsMissing_InputsOtherThanYamlDoNotAffectDirectoryCreation(
            [Values] DelayMode delayMode,
            [Values(FindTimeoutSeconds, OtherFindTimeoutSeconds)] float findTimeoutSeconds)
        {
            DeleteUkaiTemporaryDirectory();

            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);

            AssertDirectoryCreatedWithFile(actual);
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_CalledTwice_InputsOtherThanYamlDoNotAffectPathUniqueness(
            [Values] DelayMode delayMode,
            [Values(FindTimeoutSeconds, OtherFindTimeoutSeconds)] float findTimeoutSeconds)
        {
            var first = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);
            var second = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);

            AssertDifferentExistingFiles(first, second);
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_InputsOtherThanYamlDoNotAffectFixedConfig(
            [Values] DelayMode delayMode,
            [Values(FindTimeoutSeconds, OtherFindTimeoutSeconds)] float findTimeoutSeconds)
        {
            var path = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);

            AssertFixedConfig(path);
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_AnyDelayMode_FindTimeoutSecondsDoesNotAffectDelayMode(
            [Values(FindTimeoutSeconds, OtherFindTimeoutSeconds)]
            float findTimeoutSeconds)
        {
            await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.DelayByFrameCount, findTimeoutSeconds);

            Assert.That(ReplayController.Instance.Config.DelayMode, Is.EqualTo(DelayMode.DelayByFrameCount));
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_AnyFindTimeoutSeconds_DelayModeDoesNotAffectTimeoutSeconds(
            [Values] DelayMode delayMode)
        {
            await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, OtherFindTimeoutSeconds);

            Assert.That(ReplayController.Instance.Config.TimeoutSeconds, Is.EqualTo(OtherFindTimeoutSeconds));
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_TargetGameObjectNotFound_DelayModeDoesNotAffectTimeoutException(
            [Values] DelayMode delayMode)
        {
            var actual = await CatchReplayAsync(ClickActionYaml, delayMode, FindTimeoutSecondsToTimeOut);

            Assert.That(actual, Is.TypeOf<TimeoutException>());
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_TargetGameObjectNotFound_DelayModeDoesNotAffectKeepingWrittenFile(
            [Values] DelayMode delayMode)
        {
            var filesBefore = GetYamlFiles();

            await CatchReplayAsync(ClickActionYaml, delayMode, FindTimeoutSecondsToTimeOut);

            AssertNewClickActionYamlFileKept(filesBefore);
        }
    }
}
