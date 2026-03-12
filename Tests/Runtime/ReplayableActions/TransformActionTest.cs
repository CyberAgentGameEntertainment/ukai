// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI.Extensions;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class TransformActionTest
    {
        private readonly Vector3 _position = new Vector3(2, 3, 5);
        private readonly Quaternion _rotation = Quaternion.Euler(7, 11, 13);
        private readonly Vector3 _scale = new Vector3(17, 19, 23);

        private static GameObject CreateParent(string name = "Parent")
        {
            var parent = new GameObject(name);
            parent.transform.SetLocalPositionAndRotation(new Vector3(29, 31, 37), Quaternion.Euler(41, 43, 47));
            parent.transform.localScale = new Vector3(53, 59, 61);
            return parent;
        }

        [Test]
        [SuppressMessage("ReSharper", "ConvertToConstant.Local")]
        public void ConstructorWithTransform_SetsProperties()
        {
            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = CreateParent(parentName);

            var objName = "Constructor test transform";
            var objPath = $"/{parentName}/{objName}";
            var obj = new GameObject(objName);
            obj.transform.SetParent(parent.transform);
            obj.transform.SetLocalPositionAndRotation(_position, _rotation);
            obj.transform.localScale = _scale;

            var actual = new TransformAction(obj.transform);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.TransformTarget, Is.TypeOf<ReplayableObject>());
            Assert.That(actual.TransformTarget.Name, Is.EqualTo(objName));
            Assert.That(actual.TransformTarget.Path, Is.EqualTo(objPath));
            Assert.That(actual.Position, Is.EqualTo(_position).Using(Vector3EqualityComparer.Instance));
            Assert.That(actual.Rotation, Is.EqualTo(_rotation).Using(QuaternionEqualityComparer.Instance));
            Assert.That(actual.Scale, Is.EqualTo(_scale).Using(Vector3EqualityComparer.Instance));
        }

        [Test]
        [CreateScene]
        public async Task ReplayActionAsync_WithReplayableObject_ReproduceTransform()
        {
            var parent = CreateParent();
            var obj = new GameObject();
            obj.transform.SetParent(parent.transform);

            var sut = new TransformAction(
                transformTarget: new ReplayableObject(
                    name: obj.name,
                    path: obj.transform.GetPath()),
                position: _position,
                rotation: _rotation,
                scale: _scale,
                frameCount: 0,
                unscaledTime: 0f,
                screenshot: null);
            var controller = ReplayController.Instance;
            controller.SetupTools(new ReplayConfig { TimeoutSeconds = 0.1f });
            await sut.ReplayActionAsync(controller);

            Assert.That(obj.transform.localPosition, Is.EqualTo(_position).Using(Vector3EqualityComparer.Instance));
            Assert.That(obj.transform.localRotation, Is.EqualTo(_rotation).Using(QuaternionEqualityComparer.Instance));
            Assert.That(obj.transform.localScale, Is.EqualTo(_scale).Using(Vector3EqualityComparer.Instance));
        }

        [Test]
        [CreateScene]
        public async Task RoundTripTest_ReproduceTransform()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var parent = CreateParent();
            var obj = new GameObject();
            obj.transform.SetParent(parent.transform);
            obj.transform.SetLocalPositionAndRotation(_position, _rotation);
            obj.transform.localScale = _scale;

            var action = new TransformAction(obj.transform);

            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Reset
            obj.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            obj.transform.localScale = Vector3.one;
            await Awaitable.NextFrameAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new ReplayConfig { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            Assert.That(obj.transform.localPosition, Is.EqualTo(_position).Using(Vector3EqualityComparer.Instance));
            Assert.That(obj.transform.localRotation, Is.EqualTo(_rotation).Using(QuaternionEqualityComparer.Instance));
            Assert.That(obj.transform.localScale, Is.EqualTo(_scale).Using(Vector3EqualityComparer.Instance));
        }
    }
}
