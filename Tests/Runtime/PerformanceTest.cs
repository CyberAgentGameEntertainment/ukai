// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#if ENABLE_PERFORMANCE_TESTING
using System.Collections;
using System.IO;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using Unity.Profiling;
using Unity.PerformanceTesting;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ukai
{
    [TestFixture]
    public class PerformanceTest
    {
        private const string MeasurePackageVersion = "0.11.0-VYaml";
        private const string TestScene = "../Scenes/ButtonTest.unity";
        private const string GcAllocatedInFrame = "GC Allocated In Frame";
        private const string GcAllocatedBytes = "GC.Allocated.Bytes";
        private const int WarmupCount = 3;
        private const int SampleCount = 10;

        private static readonly string s_emptyYamlPath =
            Path.GetFullPath("Packages/jp.co.cyberagent.ukai/Tests/TestData/PerformanceEmpty.yaml");

        private static readonly string s_singleClickYamlPath =
            Path.GetFullPath("Packages/jp.co.cyberagent.ukai/Tests/TestData/PerformanceSingleClickAction.yaml");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            CaptureController.DisposeInstance();
            ReplayController.DisposeInstance();
            System.GC.Collect();
            yield return null;
        }

        [UnityTest]
        [Performance, Version(MeasurePackageVersion)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(TestScene)]
        public IEnumerator MeasureCaptureSession_StartStop_RecordsFrameTimeSamples()
        {
            yield return UniTask.ToCoroutine(async () => await Awaitable.NextFrameAsync());

            var outputPath = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new CaptureConfig
            {
                OutputPath = outputPath,
                ShowMetadataDialog = false,
                TakeScreenshot = false,
            };

            yield return MeasureWithGC(() => UniTask.ToCoroutine(async () =>
            {
                await CaptureController.Instance.StartCaptureAsync(config);
                await CaptureController.Instance.StopCaptureAsync();
            }));

            Assert.That(outputPath, Does.Exist);
        }

        [UnityTest]
        [Performance, Version(MeasurePackageVersion)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(TestScene)]
        public IEnumerator MeasureCaptureSession_ClickAction_RecordsFrameTimeSamples()
        {
            yield return UniTask.ToCoroutine(async () => await Awaitable.NextFrameAsync());

            var spy = Object.FindAnyObjectByType<SpyButton>();
            var outputPath = PathHelper.CreateTemporaryFilePath("yaml");
            var config = new CaptureConfig
            {
                OutputPath = outputPath,
                ShowMetadataDialog = false,
                TakeScreenshot = false,
            };

            yield return UniTask.ToCoroutine(async () =>
                await CaptureController.Instance.StartCaptureAsync(config));

            yield return MeasureWithGC(() => UniTask.ToCoroutine(async () =>
            {
                var action = new ClickAction(spy.gameObject, new Vector2(2f, 3f));
                await CaptureController.Instance.CaptureActionAsync(action, false);
            }));

            yield return UniTask.ToCoroutine(async () =>
                await CaptureController.Instance.StopCaptureAsync());

            Assert.That(outputPath, Does.Exist);
        }

        [UnityTest]
        [Performance, Version(MeasurePackageVersion)]
        [LoadScene(TestScene)]
        public IEnumerator MeasureReplaySession_StartStopOnly_RecordsFrameTimeSamples()
        {
            yield return UniTask.ToCoroutine(async () => await Awaitable.NextFrameAsync());

            var replayConfig = new ReplayConfig
            {
                FilePath = s_emptyYamlPath,
                TimeoutSeconds = 0.1f,
                ShowActionSequenceWindow = false,
                LogException = true,
            };

            yield return MeasureWithGC(() => UniTask.ToCoroutine(async () =>
                await ReplayController.Instance.StartReplayAsync(replayConfig)));
        }

        [UnityTest]
        [Performance, Version(MeasurePackageVersion)]
        [LoadScene(TestScene)]
        public IEnumerator MeasureReplaySession_Replay1ClickAction_RecordsFrameTimeSamples()
        {
            yield return UniTask.ToCoroutine(async () => await Awaitable.NextFrameAsync());

            var replayConfig = new ReplayConfig
            {
                FilePath = s_singleClickYamlPath,
                TimeoutSeconds = 0.1f,
                ShowActionSequenceWindow = false,
                LogException = true,
            };

            yield return MeasureWithGC(() => UniTask.ToCoroutine(async () =>
                await ReplayController.Instance.StartReplayAsync(replayConfig)));
        }

        // WarmupCount warm-up runs followed by SampleCount measured runs — equivalent to
        // Measure.Frames().WarmupCount(WarmupCount).MeasurementCount(SampleCount).Run(),
        // but with an async body executed each iteration rather than a bare yield return null.
        private static IEnumerator MeasureWithGC(System.Func<IEnumerator> body)
        {
            for (var i = 0; i < WarmupCount; i++)
                yield return body();

            using var gcRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, GcAllocatedInFrame, 1000);
            System.GC.Collect();
            yield return null;

            for (var i = 0; i < SampleCount; i++)
            {
                using (Measure.Frames().Scope())
                    yield return body();
            }

            long totalBytes = 0;
            for (var i = 0; i < gcRecorder.Count; i++)
                totalBytes += gcRecorder.GetSample(i).Value;
            Measure.Custom(new SampleGroup(GcAllocatedBytes, SampleUnit.Byte), totalBytes);
        }
    }
}
#endif
