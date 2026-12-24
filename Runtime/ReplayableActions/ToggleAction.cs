// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Ukai.ReplayableActions.Objects;
using Ukai.Extensions;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using UnityEngine;
using VYaml.Annotations;
using UnityEngine.UI;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Capture and replay that value changed a <see cref="UnityEngine.UI.Toggle"/>.
    /// </summary>
    [YamlObject]
    public partial class ToggleAction : ReplayableAction
    {
        /// <summary>
        /// Toggle target <c>GameObject</c>.
        /// </summary>
        public IReplayableObject ToggleTarget { get; set; }

        /// <summary>
        /// Changed value.
        /// </summary>
        public bool IsOn { get; set; }

        /// <summary>
        /// Pageable or scrollable UI components (e.g., Scroll view, Carousel, Paged dialog) the <c>ToggleTarget</c> is on.
        /// </summary>
        public IReplayableObject? Paginator { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override DelayType DelayType => DelayType.DelayBeforeAction;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override bool IgnoreClipping => false;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override string? IconText
        {
            get
            {
                if (ToggleTarget is ReplayableToggle toggle && !string.IsNullOrEmpty(toggle.Text))
                {
                    return toggle.Text;
                }
                else
                {
                    return ToggleTarget.Name;
                }
            }
        }

        /// <summary>
        /// Constructor that leaves every property at its default value.
        /// </summary>
#pragma warning disable CS8618
        [YamlConstructor]
        public ToggleAction()
        {
        }
#pragma warning restore CS8618

        /// <summary>
        /// Constructor to use when capturing an action.
        /// You must call it from <see cref="Toggle.onValueChanged"/> instead of <c>OnPointerClick</c>. Pass the changed value to <see cref="Toggle.isOn"/>.
        /// </summary>
        /// <param name="toggle">Toggle target <c>GameObject</c> with a <see cref="UnityEngine.UI.Toggle"/></param>
        public ToggleAction(Toggle toggle)
        {
            ToggleTarget = new ReplayableToggle(toggle);
            IsOn = toggle.isOn;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(toggle.gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        /// <summary>
        /// Constructor to use when capturing an action of a toggle that is not a <see cref="UnityEngine.UI.Toggle"/>.
        /// You must call it when the value has changed, instead of <c>OnPointerClick</c>.
        /// </summary>
        /// <param name="gameObject">Toggle target <see cref="UnityEngine.GameObject"/></param>
        /// <param name="isOn">Changed value</param>
        public ToggleAction(GameObject gameObject, bool isOn)
        {
            ToggleTarget = new ReplayableObject(gameObject);
            IsOn = isOn;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        /// <inheritdoc/>
        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            IGameObjectMatcher matcher = ToggleTarget switch
            {
                ReplayableToggle toggle => new ToggleMatcher(name: toggle.Name, path: toggle.Path, text: toggle.Text),
                ReplayableObject obj => new ComponentMatcher(name: obj.Name, path: obj.Path),
                _ => throw new ArgumentException("Not supported type", nameof(ToggleTarget))
            };

            var finder = controller.Finder;
            var (result, _) = await controller.Config.PaginatorPool.FindWithPaginatorAsync(Paginator, finder,
                matcher, cancellationToken: cancellationToken);

            var @operator = controller.OperatorPool.Rent<UguiToggleOperator>();
            try
            {
                await @operator.OperateAsync(result.GameObject, IsOn, result.RaycastResult, cancellationToken);
            }
            finally
            {
                controller.OperatorPool.Return(@operator);
            }
        }
    }
}
