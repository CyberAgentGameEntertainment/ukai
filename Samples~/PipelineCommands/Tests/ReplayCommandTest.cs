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

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_ReturnsPathOfYamlFileInUkaiTemporaryDirectory()
        {
            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);

            Assert.That(Path.GetDirectoryName(actual), Is.EqualTo(s_ukaiTemporaryDirectory), "directory");
            Assert.That(Path.GetExtension(actual), Is.EqualTo(".yaml"), "extension");
            Assert.That(File.Exists(actual), Is.True, "file exists");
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
            if (Directory.Exists(s_ukaiTemporaryDirectory))
            {
                Directory.Delete(s_ukaiTemporaryDirectory, true);
            }

            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);

            Assert.That(Directory.Exists(s_ukaiTemporaryDirectory), Is.True, "directory exists");
            Assert.That(File.Exists(actual), Is.True, "file exists");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayAsync_CalledTwice_ReturnsDifferentPathsOfExistingFiles()
        {
            var first = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);
            var second = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);

            Assert.That(second, Is.Not.EqualTo(first), "different paths");
            Assert.That(File.Exists(first), Is.True, "first file exists");
            Assert.That(File.Exists(second), Is.True, "second file exists");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_ReplaysReturnedFileWithFixedConfig()
        {
            var path = await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.NoDelay, FindTimeoutSeconds);

            var actual = ReplayController.Instance.Config;
            Assert.That(actual.FilePath, Is.EqualTo(path), "FilePath");
            Assert.That(actual.LogException, Is.True, "LogException");
            Assert.That(actual.ShowActionSequenceWindow, Is.False, "ShowActionSequenceWindow");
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
            [Values(7f)] float findTimeoutSeconds)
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

            Assert.That(GetYamlFiles(), Has.Some.Matches<string>(x =>
                Array.IndexOf(filesBefore, x) < 0 && File.ReadAllText(x) == ClickActionYaml));
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_InputsOtherThanYamlDoNotAffectReturnedPathLocation(
            [Values] DelayMode delayMode, [Values(FindTimeoutSeconds, 7f)] float findTimeoutSeconds)
        {
            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);

            Assert.That(Path.GetDirectoryName(actual), Is.EqualTo(s_ukaiTemporaryDirectory), "directory");
            Assert.That(Path.GetExtension(actual), Is.EqualTo(".yaml"), "extension");
            Assert.That(File.Exists(actual), Is.True, "file exists");
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_InputsOtherThanYamlDoNotAffectWrittenContent(
            [Values] DelayMode delayMode, [Values(FindTimeoutSeconds, 7f)] float findTimeoutSeconds)
        {
            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);

            Assert.That(File.ReadAllText(actual), Is.EqualTo(NoteActionYaml));
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_UkaiDirectoryIsMissing_InputsOtherThanYamlDoNotAffectDirectoryCreation(
            [Values] DelayMode delayMode, [Values(FindTimeoutSeconds, 7f)] float findTimeoutSeconds)
        {
            if (Directory.Exists(s_ukaiTemporaryDirectory))
            {
                Directory.Delete(s_ukaiTemporaryDirectory, true);
            }

            var actual = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);

            Assert.That(Directory.Exists(s_ukaiTemporaryDirectory), Is.True, "directory exists");
            Assert.That(File.Exists(actual), Is.True, "file exists");
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_CalledTwice_InputsOtherThanYamlDoNotAffectPathUniqueness(
            [Values] DelayMode delayMode, [Values(FindTimeoutSeconds, 7f)] float findTimeoutSeconds)
        {
            var first = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);
            var second = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);

            Assert.That(second, Is.Not.EqualTo(first), "different paths");
            Assert.That(File.Exists(first), Is.True, "first file exists");
            Assert.That(File.Exists(second), Is.True, "second file exists");
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_ReplaySucceeds_InputsOtherThanYamlDoNotAffectFixedConfig(
            [Values] DelayMode delayMode, [Values(FindTimeoutSeconds, 7f)] float findTimeoutSeconds)
        {
            var path = await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, findTimeoutSeconds);

            var actual = ReplayController.Instance.Config;
            Assert.That(actual.FilePath, Is.EqualTo(path), "FilePath");
            Assert.That(actual.LogException, Is.True, "LogException");
            Assert.That(actual.ShowActionSequenceWindow, Is.False, "ShowActionSequenceWindow");
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_AnyDelayMode_FindTimeoutSecondsDoesNotAffectDelayMode(
            [Values(FindTimeoutSeconds, 7f)] float findTimeoutSeconds)
        {
            await ReplayCommand.ReplayAsync(NoteActionYaml, DelayMode.DelayByFrameCount, findTimeoutSeconds);

            Assert.That(ReplayController.Instance.Config.DelayMode, Is.EqualTo(DelayMode.DelayByFrameCount));
        }

        [Test]
        [CreateScene]
        public async Task ReplayAsync_AnyFindTimeoutSeconds_DelayModeDoesNotAffectTimeoutSeconds(
            [Values] DelayMode delayMode)
        {
            await ReplayCommand.ReplayAsync(NoteActionYaml, delayMode, 7f);

            Assert.That(ReplayController.Instance.Config.TimeoutSeconds, Is.EqualTo(7f));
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

            Assert.That(GetYamlFiles(), Has.Some.Matches<string>(x =>
                Array.IndexOf(filesBefore, x) < 0 && File.ReadAllText(x) == ClickActionYaml));
        }
    }
}
