// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions.Objects;
using Ukai.Extensions;
using TestHelper.UI;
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
    public partial struct ToggleAction : IReplayableAction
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
        public string? IconText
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
        /// Constructor to used in tests.
        /// </summary>
        [YamlConstructor]
        public ToggleAction(IReplayableObject toggleTarget, bool isOn, IReplayableObject? paginator, int frameCount,
            float unscaledTime, string? screenshot)
        {
            ToggleTarget = toggleTarget;
            IsOn = isOn;
            Paginator = paginator;
            FrameCount = frameCount;
            UnscaledTime = unscaledTime;
            Screenshot = screenshot;
            ReplaySequence = 0;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// You must call it from <c>OnValueChanged</c> instead of <c>OnClick</c>. Pass the changed value to <see cref="Toggle.isOn"/>.
        /// </summary>
        /// <param name="toggle">Toggle target <c>GameObject</c> with a <see cref="UnityEngine.UI.Toggle"/></param>
        public ToggleAction(Toggle toggle)
        {
            ToggleTarget = new ReplayableToggle(toggle);
            IsOn = toggle.isOn;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(toggle.gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
        }

        /// <inheritdoc/>
        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            IGameObjectMatcher matcher = ToggleTarget switch
            {
                ReplayableToggle toggle => new ToggleMatcher(name: toggle.Name, path: toggle.Path, text: toggle.Text),
                ReplayableObject obj => new ComponentMatcher(name: obj.Name, path: obj.Path),
                _ => throw new ArgumentException("Not supported type", nameof(ToggleTarget))
            };

            var finder = controller.Finder;
            var paginatorPool = controller.Config.PaginatorPool;
            var paginator = await paginatorPool.RentPaginatorAsync(Paginator, finder, cancellationToken);
            GameObjectFinderResult result;
            try
            {
                result = await finder.FindByMatcherAsync(matcher, interactable: true, paginator: paginator,
                    cancellationToken: cancellationToken);
            }
            finally
            {
                if (paginator != null)
                {
                    paginatorPool.Return(paginator);
                }
            }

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
