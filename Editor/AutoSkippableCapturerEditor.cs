// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Ukai.Components;
using UnityEditor;
using UnityEditor.EventSystems;

namespace Ukai.Editor
{
    /// <summary>
    /// Inspector of the capturers that have the <c>autoSkippable</c> field.
    /// </summary>
    /// <remarks>
    /// uGUI's <see cref="EventTriggerEditor"/> applies to every <c>EventTrigger</c> subclass and draws only the event list,
    /// so without this editor the field would not appear in the Inspector.
    /// </remarks>
    internal abstract class AutoSkippableCapturerEditor : EventTriggerEditor
    {
        private SerializedProperty _autoSkippableProperty = null!;

        /// <inheritdoc/>
        protected override void OnEnable()
        {
            base.OnEnable();
            _autoSkippableProperty = serializedObject.FindProperty("autoSkippable");
        }

        /// <inheritdoc/>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(_autoSkippableProperty);
            serializedObject.ApplyModifiedProperties();

            base.OnInspectorGUI();
        }
    }

    // CustomEditor does not allow multiple attributes on one class, so each capturer gets its own subclass.
    [CustomEditor(typeof(ClickCapturer))]
    internal class ClickCapturerEditor : AutoSkippableCapturerEditor
    {
    }

    [CustomEditor(typeof(DragCapturer))]
    internal class DragCapturerEditor : AutoSkippableCapturerEditor
    {
    }
}
