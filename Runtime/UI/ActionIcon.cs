// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using Ukai.ReplayableActions;
using UnityEngine;
using UnityEngine.EventSystems;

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
        private GameObject? _skippedPict;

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
                return _onErrorPict && _onErrorPict.activeSelf;
            }
            set
            {
                _onErrorPict?.SetActive(value);
            }
        }

        /// <summary>
        /// Should show a skipped icon. Showing it hides the error icon.
        /// </summary>
        public bool OnSkipped
        {
            get
            {
                return _skippedPict && _skippedPict.activeSelf;
            }
            set
            {
                _skippedPict?.SetActive(value);
                if (value)
                {
                    OnError = false; // the skipped badge replaces the error badge
                }
            }
        }

        private void Awake()
        {
            _iconBorder = transform.Find("Border")?.gameObject;
            _iconParent = transform.Find("Icon")?.gameObject;
            _onErrorPict = transform.Find("OnErrorPict")?.gameObject;
            _skippedPict = transform.Find("SkippedPict")?.gameObject;
        }

        private void OnEnable()
        {
            OnHighlight = false;
            OnError = false;
            OnSkipped = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            OnClick?.Invoke(Action);
        }
    }
}
