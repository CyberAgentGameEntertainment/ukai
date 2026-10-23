// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions.Objects;
using TestHelper.UI.GameObjectMatchers;
using UnityEngine;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Capture and replay the local position and angle of the <see cref="Transform"/>.
    /// It is mainly intended to capture the <c>Camera</c> position and angle.
    /// </summary>
    [YamlObject]
    public partial class TransformAction : ReplayableAction
    {
        /// <summary>
        /// Transform target <c>GameObject</c>.
        /// </summary>
        public IReplayableObject TransformTarget { get; set; }

        /// <summary>
        /// Local position of the <see cref="Transform"/>.
        /// </summary>
        public Vector3 Position { get; set; }

        /// <summary>
        /// Local rotation of the <see cref="Transform"/>.
        /// </summary>
        public Quaternion Rotation { get; set; }

        /// <summary>
        /// Local scale of the <see cref="Transform"/>.
        /// </summary>
        public Vector3 Scale { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override DelayType DelayType => DelayType.DelayBeforeAction;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override bool IgnoreClipping => false;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override string IconText => TransformTarget.Name;

        /// <summary>
        /// Constructor to used in tests.
        /// </summary>
        [YamlConstructor]
        public TransformAction(IReplayableObject transformTarget, Vector3 position, Quaternion rotation, Vector3 scale,
            int frameCount, float unscaledTime, string? screenshot)
        {
            TransformTarget = transformTarget;
            Position = position;
            Rotation = rotation;
            Scale = scale;
            FrameCount = frameCount;
            UnscaledTime = unscaledTime;
            Screenshot = screenshot;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// If the camera angle change is a drag operation, it is expected to be called at the <c>OnEndDrag</c> timing.
        /// </summary>
        public TransformAction(Transform transform)
        {
            TransformTarget = new ReplayableObject(transform.gameObject);
            Position = transform.localPosition;
            Rotation = transform.localRotation;
            Scale = transform.localScale;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        /// <inheritdoc/>
        public override async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Transform), name: TransformTarget.Name,
                path: TransformTarget.Path);
            var finder = controller.Finder;
            var result = await finder.FindByMatcherAsync(matcher, reachable: false, interactable: false,
                cancellationToken: cancellationToken);

            result.GameObject.transform.SetLocalPositionAndRotation(Position, Rotation);
            result.GameObject.transform.localScale = Scale;
        }
    }
}
