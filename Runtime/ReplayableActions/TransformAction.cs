// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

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
    [YamlObject(NamingConvention.LowerCamelCase)]
    public partial struct TransformAction : IReplayableAction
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
        public int FrameCount { get; set; }

        /// <inheritdoc/>
        public float UnscaledTime { get; set; }

        /// <inheritdoc/>
        public string? Screenshot { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public DelayType DelayType => DelayType.DelayBeforeAction;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public bool IgnoreClipping => false;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public uint ReplaySequence { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public string? IconText => TransformTarget.Name;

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
            ReplaySequence = 0;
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
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
        }

        /// <inheritdoc/>
        public async UniTask ReplayActionAsync(ReplayController controller,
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
