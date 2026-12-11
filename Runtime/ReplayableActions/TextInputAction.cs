// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Ukai.ReplayableActions.Objects;
using Ukai.Extensions;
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
    public partial class TextInputAction : ReplayableAction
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
        [YamlIgnore] // Not serialized.
        public override DelayType DelayType => DelayType.DelayBeforeAction;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override bool IgnoreClipping => false;

        /// <inheritdoc/>
        [YamlIgnore] // Not serialized.
        public override string IconText => InputTarget.Name;

        /// <summary>
        /// Constructor that leaves every property at its default value.
        /// </summary>
#pragma warning disable CS8618
        [YamlConstructor]
        public TextInputAction()
        {
        }
#pragma warning restore CS8618

        /// <summary>
        /// Constructor to use when capturing an action.
        /// You must call it from <see cref="InputField.onEndEdit"/> instead of <see cref="InputField.onValueChanged"/>, which captures an action for each keystroke.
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
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// You must call it from <see cref="TMP_InputField.onEndEdit"/> instead of <see cref="TMP_InputField.onValueChanged"/>, which captures an action for each keystroke.
        /// You must call it after set text to <see cref="TMP_InputField.text"/>.
        /// </summary>
        /// <param name="inputField">Text input target <c>GameObject</c> with a <see cref="TMP_InputField"/></param>
        public TextInputAction(TMP_InputField inputField)
        {
            InputTarget = new ReplayableObject(inputField.gameObject);
            Text = inputField.text;
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(inputField.gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        /// <inheritdoc/>
        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            var matcher = new ComponentMatcher(name: InputTarget.Name, path: InputTarget.Path);
            var finder = controller.Finder;
            var (result, _) = await controller.Config.PaginatorPool.FindWithPaginatorAsync(Paginator, finder,
                matcher, reachable: true, interactable: true, cancellationToken: cancellationToken);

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
