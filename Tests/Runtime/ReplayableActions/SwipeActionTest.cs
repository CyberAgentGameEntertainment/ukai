// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class SwipeActionTest
    {
        [Test]
        [CreateScene]
        public void Constructor_PropertiesSets()
        {
            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = new GameObject(parentName);

            var swipeTargetName = "Constructor test toggle";
            var swipeTargetPath = $"/{parentName}/{swipeTargetName}";
            var swipeTarget = GameObject.CreatePrimitive(PrimitiveType.Cube);
            swipeTarget.name = swipeTargetName;
            swipeTarget.transform.SetParent(parent.transform);
            swipeTarget.transform.position = Vector3.zero; // decoy

            var beginPosition = new Vector2(-200, -100);
            var endPosition = new Vector2(100, 200);
            var duration = 0.2f;
            var durationFrames = 6;

            var actual = new SwipeAction(swipeTarget, beginPosition, endPosition, duration, durationFrames);

            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.SwipeTarget, Is.TypeOf<ReplayableObject>());
            Assert.That(actual.BeginPosition, Is.EqualTo(beginPosition));
            Assert.That(actual.EndPosition, Is.EqualTo(endPosition));
            Assert.That(actual.Duration, Is.EqualTo(duration));
            Assert.That(actual.DurationFrames, Is.EqualTo(durationFrames));

            var actualObject = (ReplayableObject)actual.SwipeTarget;
            Assert.That(actualObject.Name, Is.EqualTo(swipeTargetName));
            Assert.That(actualObject.Path, Is.EqualTo(swipeTargetPath));
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.VGA)]
        [LoadScene("../../Scenes/DragTest.unity")]
        [TimeScale(10.0f)]
        public async Task RoundTripTest_ReproduceOperation()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var finder = new GameObjectFinder(0.1D);
            var result = await finder.FindByNameAsync("Image");
            var swipeTarget = result.GameObject;
            var beginPosition = result.RaycastResult.screenPosition;
            var endPosition = new Vector2(400, 300);
            var duration = 0.2f;
            var durationFrames = 6;
            var action = new SwipeAction(swipeTarget, beginPosition, endPosition, duration, durationFrames);

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            var actual = RectTransformUtility.WorldToScreenPoint(null, swipeTarget.transform.position);
            Assert.That(actual, Is.EqualTo(endPosition).Using(new Vector2EqualityComparer(1f)));
        }
    }
}
