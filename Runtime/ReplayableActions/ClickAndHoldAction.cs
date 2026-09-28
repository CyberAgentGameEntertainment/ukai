// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using Ukai.ReplayableActions.Objects;
using Ukai.Extensions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Capture and replay that click-and-hold a <see cref="UnityEngine.UI.Button"/> or <see cref="UnityEngine.GameObject"/>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="ClickAction"/> instead if you need a simple click action.
    /// Use <see cref="DragAction"/> instead if you need to capture other actions while holding down.
    /// </remarks>
    [YamlObject]
    public partial struct ClickAndHoldAction : IMultiFrameReplayableAction
    {
        /// <summary>
        /// Click target <c>GameObject</c>.
        /// </summary>
        public IReplayableObject ClickTarget { get; set; }

        /// <summary>
        /// Click screen position.
        /// </summary>
        public Vector2 ClickPosition { get; set; }

        /// <summary>
        /// Notes for the click object and/or position.
        /// It can be used as additional information for buttons with multiple responsibilities or when the position is meaningful.
        /// Ignored during replays.
        /// </summary>
        public string? Notes { get; set; }

        /// <summary>
        /// Pageable or scrollable UI components (e.g., Scroll view, Carousel, Paged dialog) the <c>ClickTarget</c> is on.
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
                if (ClickTarget is ReplayableButton button && !string.IsNullOrEmpty(button.Text))
                {
                    return button.Text;
                }
                else
                {
                    return ClickTarget.Name;
                }
            }
        }

        /// <inheritdoc/>
        public float Duration { get; set; }

        /// <inheritdoc/>
        public int DurationFrames { get; set; }

        [YamlConstructor]
        internal ClickAndHoldAction(IReplayableObject clickTarget, Vector2 clickPosition, string? notes,
            IReplayableObject? paginator, int frameCount, float unscaledTime, string? screenshot,
            float duration, int durationFrames)
        {
            ClickTarget = clickTarget;
            ClickPosition = clickPosition;
            Notes = notes;
            Paginator = paginator;
            FrameCount = frameCount;
            UnscaledTime = unscaledTime;
            Screenshot = screenshot;
            Duration = duration;
            DurationFrames = durationFrames;
            ReplaySequence = 0;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="button">Click target <c>GameObject</c> with a <see cref="UnityEngine.UI.Button"/></param>
        /// <param name="duration">Duration of the action (start to end) in seconds.</param>
        /// <param name="durationFrames">Duration of the action (start to end) in frames.</param>
        /// <param name="clickPosition">Click screen position</param>
        /// <param name="notes">Notes for the click object and/or position</param>
        public ClickAndHoldAction(Button button, float duration, int durationFrames,
            Vector2 clickPosition = default, string? notes = null)
        {
            ClickTarget = new ReplayableButton(button);
            ClickPosition = clickPosition;
            Notes = notes;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(button.gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
            Duration = duration;
            DurationFrames = durationFrames;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="gameObject">Click target <see cref="UnityEngine.GameObject"/></param>
        /// <param name="duration">Duration of the action (start to end) in seconds.</param>
        /// <param name="durationFrames">Duration of the action (start to end) in frames.</param>
        /// <param name="clickPosition">Click screen position</param>
        /// <param name="notes">Notes for the click object and/or position</param>
        public ClickAndHoldAction(GameObject gameObject, float duration, int durationFrames,
            Vector2 clickPosition = default, string? notes = null)
        {
            ClickTarget = new ReplayableObject(gameObject);
            ClickPosition = clickPosition;
            Notes = notes;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
            Duration = duration;
            DurationFrames = durationFrames;
        }

        /// <inheritdoc/>
        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            IGameObjectMatcher matcher = ClickTarget switch
            {
                ReplayableButton button => new ButtonMatcher(name: button.Name, path: button.Path,
                    text: button.Text,
                    texture: button.Texture),
                ReplayableObject obj => new ComponentMatcher(name: obj.Name, path: obj.Path),
                _ => throw new ArgumentException("Not supported type", nameof(ClickTarget))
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

            RaycastResult raycastResult;
            if (paginator == null && ClickPosition != default)
            {
                raycastResult = new RaycastResult()
                    { screenPosition = controller.GetScaledScreenPosition(ClickPosition) };
            }
            else
            {
                raycastResult = result.RaycastResult;
            }

            var millis = (int)(Duration * 1000);
            var @operator = controller.OperatorPool.Rent<UguiClickAndHoldOperator>();
            try
            {
                await @operator.OperateAsync(result.GameObject, millis, raycastResult, cancellationToken);
            }
            finally
            {
                controller.OperatorPool.Return(@operator);
            }
        }
    }
}
