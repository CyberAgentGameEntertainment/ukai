// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Ukai.UI;
using Ukai.UI.Common;
using UnityEditor;
using UnityEngine;

namespace Ukai.Editor.UI
{
    [TestFixture]
    public class DialogViewPrefabConsistencyTest
    {
        private static readonly Dictionary<string, Type> s_viewTypes = new()
        {
            { "CaptureDialog", typeof(CaptureDialogView) },
            { "ConditionsDialog", typeof(ConditionsDialogView) },
            { "ConfirmDialog", typeof(ConfirmDialogView) },
            { "DeviceNameDialog", typeof(DeviceNameDialogView) },
            { "DownloadDialog", typeof(DownloadDialogView) },
            { "ErrorDialog", typeof(ErrorDialogView) },
            { "ManageDialog", typeof(ManageDialogView) },
            { "MetadataDialog", typeof(MetadataDialogView) },
            { "ReplayDialog", typeof(ReplayDialogView) },
            { "AddTagDialog", typeof(AddTagDialogView) },
        };

        private static readonly Dictionary<string, Dictionary<string, string>> s_expectedTargetNames = new()
        {
            ["CaptureDialog"] = new Dictionary<string, string>
            {
                { "ScreenshotScaleInputField", "ScreenshotScale" },
                { "CloseButton", "CloseButton" },
                { "StartButton", "StartButton" },
            },
            ["ConditionsDialog"] = new Dictionary<string, string>
            {
                { "DeviceDropdown", "Device" },
                { "FromDateInputField", "FromDate" },
                { "ToDateInputField", "ToDate" },
                { "OkButton", "OkButton" },
                { "CancelButton", "CancelButton" },
            },
            ["ConfirmDialog"] = new Dictionary<string, string>
            {
                { "MessageText", "Message" },
                { "ConfirmButton", "ConfirmButton" },
                { "DismissButton", "DismissButton" },
            },
            ["DeviceNameDialog"] = new Dictionary<string, string>
            {
                { "DeviceNameInputField", "DeviceName" },
                { "SaveButton", "SaveButton" },
                { "CancelButton", "CancelButton" },
            },
            ["DownloadDialog"] = new Dictionary<string, string>
            {
                { "QueryInputField", "Query" },
                { "ConditionsButton", "ConditionsButton" },
                { "SearchButton", "SearchButton" },
                { "DownloadButton", "DownloadButton" },
                { "CloseButton", "CloseButton" },
                { "SelectAllButton", "SelectAllButton" },
                { "DeselectAllButton", "DeselectAllButton" },
            },
            ["ErrorDialog"] = new Dictionary<string, string>
            {
                { "MessageText", "Message" },
                { "OkButton", "OkButton" },
            },
            ["ManageDialog"] = new Dictionary<string, string>
            {
                { "SourceDropdown", "Source" },
                { "SelectAllButton", "SelectAllButton" },
                { "DeselectAllButton", "DeselectAllButton" },
                { "EditButton", "EditButton" },
                { "DeleteButton", "DeleteButton" },
                { "CloseButton", "CloseButton" },
            },
            ["MetadataDialog"] = new Dictionary<string, string>
            {
                { "DialogTitleText", "DialogTitle" },
                { "TitleInputField", "Title" },
                { "DescriptionInputField", "Description" },
                { "UploadToggle", "Upload" },
                { "SaveButton", "SaveButton" },
                { "SaveAndReplayButton", "SaveAndReplayButton" },
                { "CancelButton", "CancelButton" },
            },
            ["ReplayDialog"] = new Dictionary<string, string>
            {
                { "SourceDropdown", "Source" },
                { "YamlFileDropdown", "YamlFile" },
                { "DelayModeDropdown", "DelayMode" },
                { "FinderTimeoutInputField", "FinderTimeout" },
                { "FastReplayPercentInputField", "FastReplayPercent" },
                { "FastReplayTimeScaleInputField", "FastReplayTimeScale" },
                { "FastReplayEnabledToggle", "FastReplayEnabled" },
                { "LogExceptionToggle", "LogException" },
                { "VerboseLogToggle", "VerboseLog" },
                { "VisualiserToggle", "Visualiser" },
                { "CloseButton", "CloseButton" },
                { "StartButton", "StartButton" },
                { "EditMetadataButton", "EditMetadataButton" },
                { "ReplayTabLayout", "ReplayTab" },
                { "CustomPropertiesLayout", "CustomProperties" },
                { "DialogBodyLayout", "DialogBody" },
            },
            ["AddTagDialog"] = new Dictionary<string, string>
            {
                { "TagNameInputField", "TagName" },
                { "CancelButton", "CancelButton" },
                { "AddButton", "AddButton" },
                { "CandidateScroll", "CandidateScroll" },
                { "CandidateContent", "CandidateContent" },
            },
        };

        private static GameObject LoadPrefab(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Packages/jp.co.cyberagent.ukai/Resources/jp.co.cyberagent.ukai/Prefabs/{name}.prefab");
            Assume.That(prefab, Is.Not.Null);
            return prefab;
        }

        // DeclaredOnly: plain GetProperties() would also enumerate inherited MonoBehaviour
        // properties (useGUILayout, enabled, ...), whose values cannot be UnityEngine.Object.
        private static PropertyInfo[] GetViewProperties(string prefabName)
        {
            return s_viewTypes[prefabName].GetProperties(
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        }

        private static Component GetViewComponent(string prefabName)
        {
            Assume.That(LoadPrefab(prefabName).TryGetComponent(s_viewTypes[prefabName], out var view), Is.True);
            return view;
        }

        [Category("Acceptance")]
        [TestCase("CaptureDialog")]
        [TestCase("ConditionsDialog")]
        [TestCase("ConfirmDialog")]
        [TestCase("DeviceNameDialog")]
        [TestCase("DownloadDialog")]
        [TestCase("ErrorDialog")]
        [TestCase("ManageDialog")]
        [TestCase("MetadataDialog")]
        [TestCase("ReplayDialog")]
        [TestCase("AddTagDialog")]
        public void DialogPrefab_RootHasDialogViewComponent(string prefabName)
        {
            var prefab = LoadPrefab(prefabName);

            Assert.That(prefab.TryGetComponent(s_viewTypes[prefabName], out _), Is.True);
        }

        [Category("Acceptance")]
        [TestCase("CaptureDialog")]
        [TestCase("ConditionsDialog")]
        [TestCase("ConfirmDialog")]
        [TestCase("DeviceNameDialog")]
        [TestCase("DownloadDialog")]
        [TestCase("ErrorDialog")]
        [TestCase("ManageDialog")]
        [TestCase("MetadataDialog")]
        [TestCase("ReplayDialog")]
        [TestCase("AddTagDialog")]
        public void DialogPrefab_AllViewReferencesAreAssigned(string prefabName)
        {
            var view = GetViewComponent(prefabName);

            var unassignedMembers = GetViewProperties(prefabName)
                .Where(property => (UnityEngine.Object?)property.GetValue(view) == null)
                .Select(property => property.Name);

            Assert.That(unassignedMembers, Is.Empty);
        }

        [TestCase("CaptureDialog")]
        [TestCase("ConditionsDialog")]
        [TestCase("ConfirmDialog")]
        [TestCase("DeviceNameDialog")]
        [TestCase("DownloadDialog")]
        [TestCase("ErrorDialog")]
        [TestCase("ManageDialog")]
        [TestCase("MetadataDialog")]
        [TestCase("ReplayDialog")]
        [TestCase("AddTagDialog")]
        public void DialogPrefab_EachViewReferenceTargetsItsNamedGameObject(string prefabName)
        {
            var view = GetViewComponent(prefabName);

            // Comparing whole dictionaries (member name -> target GameObject name) also catches a view
            // member that has no expected entry, which a per-member lookup would silently skip.
            var actualTargetNames = GetViewProperties(prefabName).ToDictionary(
                property => property.Name,
                property => (property.GetValue(view) as Component)?.gameObject.name);

            Assert.That(actualTargetNames, Is.EqualTo(s_expectedTargetNames[prefabName]));
        }
    }
}
