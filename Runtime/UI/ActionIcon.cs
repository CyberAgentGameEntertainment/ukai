// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Action icon component.
    /// </summary>
    // [AddComponentMenu("/")] // Hide from "Add Component" picker
    internal sealed class ActionIcon : MonoBehaviour, IPointerClickHandler
    {
        private GameObject? _iconBorder;
        private GameObject? _iconParent;
        private GameObject? _onErrorPict;
        private Image? _onErrorPictImage;
        private Color _onErrorColor;

        /// <summary>
        /// Color of the error icon when the action is auto-skipped.
        /// </summary>
        internal static readonly Color AutoSkippedColor = new(1f, 0.59607846f, 0f, 1f); // #FF9800

        /// <summary>
        /// The action associated with this icon.
        /// </summary>
        public ReplayableAction? Action { get; set; }

        /// <summary>
        /// Invoked when the icon is clicked.
        /// </summary>
        public event Action<ReplayableAction?>? OnClick;

        /// <summary>
        /// Custom or default action icon <c>GameObject</c> to be displayed.
        /// </summary>
        public GameObject? Icon
        {
            get
            {
                var childCount = _iconParent!.transform.childCount;
                if (childCount == 1)
                {
                    return _iconParent.transform.GetChild(0).gameObject;
                }

                Debug.LogError($"ActionIcon: Icon parent has none or multiple children. {childCount.ToString()}");
                return null;
            }
            set
            {
                if (_iconParent == null)
                {
                    Debug.LogError("ActionIcon: Icon parent is not assigned.");
                    return;
                }

                value!.transform.SetParent(_iconParent.transform, false);
            }
        }

        /// <summary>
        /// Key used to identify the icon, which are passed to <c>ActionIconPool</c> when requesting an icon <c>GameObject</c>.
        /// <c>null</c> for default icon.
        /// </summary>
        public (string, string?)? CustomIconKey { get; set; }

        /// <summary>
        /// Should show a highlight border.
        /// </summary>
        public bool OnHighlight
        {
            get
            {
                return _iconBorder && _iconBorder.activeSelf;
            }
            set
            {
                _iconBorder?.SetActive(value);
            }
        }

        /// <summary>
        /// Should show an error icon.
        /// </summary>
        public bool OnError
        {
            get
            {
                return IsOnErrorPictShown(_onErrorColor);
            }
            set
            {
                ShowOnErrorPict(value, _onErrorColor);
            }
        }

        /// <summary>
        /// Should show an error icon in <see cref="AutoSkippedColor"/>.
        /// </summary>
        public bool OnAutoSkipped
        {
            get
            {
                return IsOnErrorPictShown(AutoSkippedColor);
            }
            set
            {
                ShowOnErrorPict(value, AutoSkippedColor);
            }
        }

        private bool IsOnErrorPictShown(Color color)
        {
            return _onErrorPict && _onErrorPict.activeSelf && _onErrorPictImage && _onErrorPictImage.color == color;
        }

        private void ShowOnErrorPict(bool value, Color color)
        {
            _onErrorPict?.SetActive(value);
            if (value && _onErrorPictImage)
            {
                _onErrorPictImage.color = color;
            }
        }

        private void Awake()
        {
            _iconBorder = transform.Find("Border")?.gameObject;
            _iconParent = transform.Find("Icon")?.gameObject;
            _onErrorPict = transform.Find("OnErrorPict")?.gameObject;
            _onErrorPictImage = _onErrorPict?.GetComponent<Image>();
            _onErrorColor = _onErrorPictImage ? _onErrorPictImage.color : Color.red;
        }

        private void OnEnable()
        {
            OnHighlight = false;
            OnError = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            OnClick?.Invoke(Action);
        }
    }
}
