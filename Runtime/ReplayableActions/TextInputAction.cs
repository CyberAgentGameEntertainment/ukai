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
        /// You must call it from <c>onEndEdit</c> of the <see cref="InputField"/> or <see cref="TMP_InputField"/> instead of <c>onValueChanged</c>, which captures an action for each keystroke.
        /// You must call it after the text is set to the <c>text</c> property.
        /// </summary>
        /// <remarks>
        /// Why not overloads taking <see cref="InputField"/> and <see cref="TMP_InputField"/>?
        /// Overload resolution would then require every caller's assembly to reference <c>Unity.TextMeshPro</c> (CS0012), even one that only uses <see cref="InputField"/>.
        /// </remarks>
        /// <param name="gameObject">Text input target <c>GameObject</c> with an <see cref="InputField"/> or a <see cref="TMP_InputField"/></param>
        /// <exception cref="ArgumentException">When <paramref name="gameObject"/> has neither an <see cref="InputField"/> nor a <see cref="TMP_InputField"/></exception>
        public TextInputAction(GameObject gameObject)
        {
            InputTarget = new ReplayableObject(gameObject);
            Text = GetText(gameObject);
            Paginator = CaptureController.Instance.PaginatorPool.FindPageableObjectInParent(gameObject);
            FrameCount = Time.frameCount;
            UnscaledTime = Time.unscaledTime;
            Screenshot = null; // Set in CaptureController.CaptureActionAsync method.
        }

        private static string GetText(GameObject gameObject)
        {
            if (gameObject.TryGetComponent<InputField>(out var inputField))
            {
                return inputField.text;
            }

            if (gameObject.TryGetComponent<TMP_InputField>(out var tmpInputField))
            {
                return tmpInputField.text;
            }

            throw new ArgumentException("GameObject has neither an InputField nor a TMP_InputField",
                nameof(gameObject));
        }

        /// <inheritdoc/>
        public override async Awaitable ReplayActionAsync(ReplayController controller,
            CancellationToken cancellationToken = default)
        {
            var matcher = new ComponentMatcher(name: InputTarget.Name, path: InputTarget.Path);
            var finder = controller.Finder;
            var (result, _) = await controller.Config.PaginatorPool.FindWithPaginatorAsync(Paginator, finder,
                matcher, cancellationToken: cancellationToken);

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
