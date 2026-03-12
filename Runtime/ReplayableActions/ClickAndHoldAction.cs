// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions.Objects;
using Ukai.ReplayableActions.Utils;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Capture and replay that click-and-hold a <see cref="UnityEngine.UI.Button"/> or <see cref="UnityEngine.GameObject"/>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="ClickAction"/> instead if you need serial click action.
    /// </remarks>
    [YamlSerializable]
    public partial struct ClickAndHoldAction : IParallelReplayableAction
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
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string Notes { get; set; }

        /// <summary>
        /// Pageable or scrollable UI components (e.g., Scroll view, Carousel, Paged dialog) the <c>ClickTarget</c> is on.
        /// </summary>
        public IReplayableObject Paginator { get; set; }

        /// <inheritdoc/>
        public int FrameCount { get; set; }

        /// <inheritdoc/>
        public float UnscaledTime { get; set; }

        /// <inheritdoc/>
        public string Screenshot { get; set; }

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
        public string IconText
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
        public int ActionId { get; set; }

        /// <inheritdoc/>
        public ParallelActionPhase ActionPhase { get; set; }

        /// <inheritdoc/>
        public float Duration { get; set; }

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public bool Invalid { get; set; }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="button">Click target <c>GameObject</c> with a <see cref="UnityEngine.UI.Button"/></param>
        /// <param name="clickPosition">Click screen position</param>
        /// <param name="notes">Notes for the click object and/or position</param>
        public ClickAndHoldAction(Button button, Vector2 clickPosition = default, string notes = null)
        {
            ClickTarget = new ReplayableButton(button);
            ClickPosition = clickPosition;
            Notes = notes;
            Paginator = PaginatorHelper.FindPageableObjectInParent(button.gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
            ActionId = ParallelActionHelper.GetNextActionId();
            ActionPhase = ParallelActionPhase.Start;
            Duration = 0f; // Set in EndDrag method.
            Invalid = false;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="gameObject">Click target <see cref="UnityEngine.GameObject"/></param>
        /// <param name="clickPosition">Click screen position</param>
        /// <param name="notes">Notes for the click object and/or position</param>
        public ClickAndHoldAction(GameObject gameObject, Vector2 clickPosition = default, string notes = null)
        {
            ClickTarget = new ReplayableObject(gameObject);
            ClickPosition = clickPosition;
            Notes = notes;
            Paginator = PaginatorHelper.FindPageableObjectInParent(gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
            ActionId = ParallelActionHelper.GetNextActionId();
            ActionPhase = ParallelActionPhase.Start;
            Duration = 0f; // Set in EndDrag method.
            Invalid = false;
        }

        /// <summary>
        /// Set state when <c>OnPointerUp</c> or <c>OnClick</c> event.
        /// </summary>
        /// <param name="notes">Notes for the click object and/or position</param>
        public void EndAction(string notes = null)
        {
            if (!string.IsNullOrEmpty(notes))
            {
                Notes = notes;
            }

            ActionPhase = ParallelActionPhase.End;
            Duration = Time.unscaledTime - UnscaledTime;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
        }

        /// <inheritdoc/>
        public void CancelAction()
        {
            Notes = "Cancelled";
            ActionPhase = ParallelActionPhase.Cancel;
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
        }

        /// <inheritdoc/>
        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            UguiClickAndHoldOperator clickAndHoldOperator = null;

            try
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
                var paginator = await PaginatorHelper.FindPaginator(Paginator, finder, cancellationToken);
                var result = await finder.FindByMatcherAsync(matcher, interactable: true, paginator: paginator,
                    cancellationToken: cancellationToken);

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

                clickAndHoldOperator = controller.OperatorPool.Rent<UguiClickAndHoldOperator>();
                await clickAndHoldOperator.OperateAsync(result.GameObject, millis, raycastResult, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw; // stop replaying
            }
            catch (Exception e)
            {
                controller.OnError(e, this);
            }
            finally
            {
                controller.OperatorPool.Return(clickAndHoldOperator);
            }
        }

        /// <inheritdoc/>
        public void CopyFrom(IParallelReplayableAction endAction)
        {
            if (endAction is not ClickAndHoldAction endClickAndHoldAction)
            {
                throw new ArgumentException($"Must be of type {nameof(ClickAndHoldAction)}", nameof(endAction));
            }

            Notes = endClickAndHoldAction.Notes;
            Duration = endClickAndHoldAction.Duration;
        }
    }
}
