// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using Ukai.Extensions;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VYaml.Annotations;
using DelayType = Ukai.ReplayableActions.DelayType;

namespace Ukai.TestDoubles
{
    [YamlObject]
    public partial struct FakeClickAction : IReplayableAction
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
        public string IconText => ClickTarget.Name;

        /// <summary>
        /// Constructor to use when replaying an action.
        /// </summary>
        [YamlConstructor]
        public FakeClickAction(IReplayableObject clickTarget, Vector2 clickPosition, string notes,
            IReplayableObject paginator, int frameCount, float unscaledTime, string screenshot)
        {
            ClickTarget = clickTarget;
            ClickPosition = clickPosition;
            Notes = notes;
            Paginator = paginator;
            FrameCount = frameCount;
            UnscaledTime = unscaledTime;
            Screenshot = screenshot;
            ReplaySequence = 0;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="button">Click target <c>GameObject</c> with a <see cref="UnityEngine.UI.Button"/></param>
        /// <param name="clickPosition">Click screen position</param>
        /// <param name="notes">Notes for the click object and/or position</param>
        public FakeClickAction(Button button, Vector2 clickPosition = default, string? notes = null)
        {
            ClickTarget = new ReplayableButton(button);
            ClickPosition = clickPosition;
            Notes = notes;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(button.gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;
            ReplaySequence = 0;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="gameObject">Click target <see cref="UnityEngine.GameObject"/></param>
        /// <param name="clickPosition">Click screen position</param>
        /// <param name="notes">Notes for the click object and/or position</param>
        public FakeClickAction(GameObject gameObject, Vector2 clickPosition = default, string? notes = null)
        {
            ClickTarget = new ReplayableObject(gameObject);
            ClickPosition = clickPosition;
            Notes = notes;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;
            ReplaySequence = 0;
        }

        /// <inheritdoc/>
        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            IGameObjectMatcher matcher = ClickTarget switch
            {
                ReplayableButton button => new ButtonMatcher(name: button.Name, path: button.Path, text: button.Text,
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

            var clickOperator = controller.OperatorPool.Rent<UguiClickOperator>();
            try
            {
                await clickOperator.OperateAsync(result.GameObject, raycastResult, cancellationToken);
            }
            finally
            {
                controller.OperatorPool.Return(clickOperator);
            }
        }
    }
}
