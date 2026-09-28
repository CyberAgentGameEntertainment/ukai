// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions.Objects;
using Ukai.Extensions;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VYaml.Annotations;

namespace Ukai.ReplayableActions
{
    /// <summary>
    /// Capture and replay that text input in <see cref="UnityEngine.UI.InputField"/> and <see cref="TMPro.TMP_InputField"/>.
    /// </summary>
    [YamlObject]
    public partial struct TextInputAction : IReplayableAction
    {
        /// <summary>
        /// Text input target <c>GameObject</c>.
        /// </summary>
        public IReplayableObject InputTarget { get; set; }

        /// <summary>
        /// Input text.
        /// </summary>
        public string Text { get; set; }

        /// <summary>
        /// Pageable or scrollable UI components (e.g., Scroll view, Carousel, Paged dialog) the <c>InputTarget</c> is on.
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
        public string IconText => InputTarget.Name;

        /// <summary>
        /// Constructor to used in tests.
        /// </summary>
        [YamlConstructor]
        public TextInputAction(IReplayableObject inputTarget, string text, IReplayableObject? paginator, int frameCount,
            float unscaledTime, string? screenshot)
        {
            InputTarget = inputTarget;
            Text = text;
            Paginator = paginator;
            FrameCount = frameCount;
            UnscaledTime = unscaledTime;
            Screenshot = screenshot;
            ReplaySequence = 0;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// You must call it after set text to <see cref="InputField.text"/>.
        /// </summary>
        /// <param name="inputField">Text input target <c>GameObject</c> with a <see cref="UnityEngine.UI.InputField"/></param>
        public TextInputAction(InputField inputField)
        {
            InputTarget = new ReplayableObject(inputField.gameObject);
            Text = inputField.text;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(inputField.gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// You must call it after set text to <see cref="TMP_InputField.text"/>.
        /// </summary>
        /// <param name="inputField">Text input target <c>GameObject</c> with a <see cref="UnityEngine.UI.InputField"/></param>
        public TextInputAction(TMP_InputField inputField)
        {
            InputTarget = new ReplayableObject(inputField.gameObject);
            Text = inputField.text;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(inputField.gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null;  // Set in CaptureController.CaptureActionAsync method.
            ReplaySequence = 0; // Set in replay time.
        }

        /// <inheritdoc/>
        public async UniTask ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            var matcher = new ComponentMatcher(name: InputTarget.Name, path: InputTarget.Path);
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

            var @operator = controller.OperatorPool.Rent<UguiTextInputOperator>();
            try
            {
                await @operator.OperateAsync(result.GameObject, Text, cancellationToken);
            }
            finally
            {
                controller.OperatorPool.Return(@operator);
            }
        }
    }
}
