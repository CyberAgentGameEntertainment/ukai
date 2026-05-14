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
        private const string MeasurePackageVersion = "0.11.0";
        private const string TestScene = "../Scenes/ButtonTest.unity";
        private const int ClickCount = 10;
        private const string GcAllocatedInFrame = "GC Allocated In Frame";
        private const string GcAllocatedBytes = "GC.Allocated.Bytes";

        private static readonly string YamlPath =
            Path.GetFullPath("Packages/jp.co.cyberagent.ukai/Tests/TestData/PerformanceClickActions.yaml");

        [SetUp]
        public void SetUp()
        {
            CaptureController.DisposeInstance();
            ReplayController.DisposeInstance();
        }

        [UnityTest]
        [Performance, Version(MeasurePackageVersion)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(TestScene)]
        public IEnumerator MeasureCaptureSession_TenClickActions_RecordsFrameTimeSamples()
        {
            yield return UniTask.ToCoroutine(async () =>
            {
                await Awaitable.NextFrameAsync();

                var spy = Object.FindAnyObjectByType<SpyButton>();
                var outputPath = PathHelper.CreateTemporaryFilePath("yaml");
                var config = new CaptureConfig
                {
                    OutputPath = outputPath,
                    ShowMetadataDialog = false,
                    TakeScreenshot = false,
                };

                await MeasureWithGC(async () =>
                {
                    await CaptureController.Instance.StartCaptureAsync(config);

                    for (var i = 0; i < ClickCount; i++)
                    {
                        var action = new ClickAction(spy.gameObject, new Vector2(2f, 3f));
                        await CaptureController.Instance.CaptureActionAsync(action, false);
                    }

                    await CaptureController.Instance.StopCaptureAsync();
                });

                // File.Exists instead of spy.ClickCount: CaptureActionAsync serializes to YAML without firing pointer events.
                Assert.That(File.Exists(outputPath), Is.True);
            });
        }

        [UnityTest]
        [Performance, Version(MeasurePackageVersion)]
        [LoadScene(TestScene)]
        public IEnumerator MeasureReplaySession_TenClickActionsFromYaml_RecordsFrameTimeSamples()
        {
            yield return UniTask.ToCoroutine(async () =>
            {
                await Awaitable.NextFrameAsync();

                var replayConfig = new ReplayConfig
                {
                    FilePath = YamlPath,
                    TimeoutSeconds = 0.1f,
                    ShowActionSequenceWindow = false,
                    LogException = true,
                };

                ReplayController.Instance.SetupTools(replayConfig);

                await MeasureWithGC(() => ReplayController.Instance.StartReplayAsync(replayConfig));
            });
        }

        private static async UniTask MeasureWithGC(System.Func<UniTask> body)
        {
            var gcRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, GcAllocatedInFrame, 1000);
            try
            {
                System.GC.Collect();

                using (Measure.Frames().Scope())
                    await body();

                long totalBytes = 0;
                for (var i = 0; i < gcRecorder.Count; i++)
                    totalBytes += gcRecorder.GetSample(i).Value;
                Measure.Custom(new SampleGroup(GcAllocatedBytes, SampleUnit.Byte), totalBytes);
            }
            finally
            {
                gcRecorder.Dispose();
            }
        }
    }
}
#endif
