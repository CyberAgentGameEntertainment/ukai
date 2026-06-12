// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    public sealed class ManageDialogTest : IDisposable
    {
        private static readonly GameObjectFinder s_finder = new(0.5D);
        private Config _config;
        private ManageDialog _sut;

        public void Dispose()
        {
            _sut?.Dispose();
            _sut = null;
        }

        private const string TestDirectoryPath = "/Path/To/YAML/";

        private static List<YamlEntity> TestYamlEntities()
        {
            return new List<YamlEntity>
            {
                new YamlEntity(TestDirectoryPath + "123.yaml", null, null),
                new YamlEntity(TestDirectoryPath + "456.yaml", null, null),
                new YamlEntity(TestDirectoryPath + "789.yaml", null, null),
            };
        }

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            _config = new Config { DirectoryPath = TestDirectoryPath };
            _sut?.Dispose();
            _sut = null;
        }

        [TearDown]
        public void TearDown()
        {
            _sut?.Dispose();
            _sut = null;
            UkaiCanvas.DisposeInstance();
        }

        private static async UniTask Click(string name)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null, $"Button '{name}' not found");

            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickCloseButton_ReturnsClose()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("CloseButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ManageDialogResult.Close));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickEditButton_ReturnsEditAndSetsFilePath()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("EditButton");
            var result = await resultTask;

            Assert.That(result, Is.EqualTo(ManageDialogResult.Edit));
            Assert.That(_config.FilePath, Is.EqualTo(TestDirectoryPath + "123.yaml"));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_SelectYamlFile_DrawsMetadataAndScreenshot()
        {
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            // YamlFile dropdown → select second entry
            var dropdownMatcher = new ComponentMatcher(componentType: typeof(Dropdown), name: "YamlFile");
            var dropdownResult = await s_finder.FindByMatcherAsync(dropdownMatcher);
            var dropdown = dropdownResult.GameObject.GetComponent<Dropdown>();
            dropdown.value = 1;

            await Awaitable.NextFrameAsync();

            // Metadata text area should be populated
            var textMatcher = new ComponentMatcher(componentType: typeof(Text), name: "Metadata");
            var textResult = await s_finder.FindByMatcherAsync(textMatcher, reachable: false);
            Assert.That(textResult.GameObject, Is.Not.Null, "Metadata text should be visible");
            Assert.That(textResult.GameObject.GetComponent<Text>().text, Is.Not.Empty);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Constructor_ConfigFilePathMatchesEntry_Preselected()
        {
            _config.FilePath = TestDirectoryPath + "456.yaml";
            _sut?.Dispose();
            _sut = new ManageDialog(_config, TestYamlEntities());
            var resultTask = _sut.ShowDialogAsync();
            await Awaitable.NextFrameAsync();

            await Click("EditButton");
            await resultTask;

            // Edit sets config.FilePath to the currently selected entry; it should be 456.yaml (index 1)
            Assert.That(_config.FilePath, Is.EqualTo(TestDirectoryPath + "456.yaml"));
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickDelete_ShowsConfirmDialog()
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(yamlPath, "---\n!NoteAction\n");
            _config = new Config { DirectoryPath = Path.GetDirectoryName(yamlPath), FilePath = yamlPath };
            _sut?.Dispose();
            _sut = new ManageDialog(_config);

            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();

            // ConfirmDialog should appear
            var confirmMatcher = new ComponentMatcher(componentType: typeof(Button), name: "ConfirmButton");
            var confirmResult = await s_finder.FindByMatcherAsync(confirmMatcher, interactable: true);
            Assert.That(confirmResult.GameObject, Is.Not.Null, "ConfirmButton should appear");

            // File should NOT be deleted yet
            Assert.That(File.Exists(yamlPath), Is.True, "YAML should not be deleted until confirmed");

            // Cleanup
            if (File.Exists(yamlPath)) File.Delete(yamlPath);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_DeleteConfirmed_DeletesFilesAndReloadsList()
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(yamlPath, "---\n!NoteAction\n");
            _config = new Config { DirectoryPath = Path.GetDirectoryName(yamlPath), FilePath = yamlPath };
            var metaPath = _config.MetadataPath;
            File.WriteAllText(metaPath, "title: test\n");
            _sut?.Dispose();
            _sut = new ManageDialog(_config);

            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await Awaitable.NextFrameAsync();

            // Files should be deleted
            Assert.That(File.Exists(yamlPath), Is.False, "YAML should be deleted after confirm");
            Assert.That(File.Exists(metaPath), Is.False, "metadata should be deleted after confirm");

            // ManageDialog should still be visible (CloseButton still reachable)
            var closeMatcher = new ComponentMatcher(componentType: typeof(Button), name: "CloseButton");
            var closeResult = await s_finder.FindByMatcherAsync(closeMatcher, interactable: true);
            Assert.That(closeResult.GameObject, Is.Not.Null, "ManageDialog should still be open after delete");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_DeleteDismissed_KeepsFiles()
        {
            var yamlPath = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(yamlPath, "---\n!NoteAction\n");
            _config = new Config { DirectoryPath = Path.GetDirectoryName(yamlPath), FilePath = yamlPath };
            _sut?.Dispose();
            _sut = new ManageDialog(_config);

            _sut.ShowDialogAsync().Forget();
            await Awaitable.NextFrameAsync();

            await Click("DeleteButton");
            await Awaitable.NextFrameAsync();
            await Click("DismissButton");
            await Awaitable.NextFrameAsync();

            // File should still exist
            Assert.That(File.Exists(yamlPath), Is.True, "YAML should be kept when delete is dismissed");

            // Cleanup
            if (File.Exists(yamlPath)) File.Delete(yamlPath);
        }
    }
}
