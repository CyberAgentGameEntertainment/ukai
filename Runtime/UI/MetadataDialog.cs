using System;
using System.IO;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Datastore;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ukai.UI
{
    internal sealed class MetadataDialog : IDisposable
    {
        private readonly GameObject _dialogRoot;
        private readonly InputField _titleInputField = null!;
        private readonly InputField _descriptionInputField = null!;
        private readonly InputField _expectedInputField = null!;
        private readonly Toggle _runAsAutomatedTestToggle = null!;
        private readonly Button _saveButton = null!;
        private readonly Button? _saveAndReplayButton;
        private readonly Button _cancelButton = null!;
        private readonly Text? _dialogTitleText;

        private readonly Metadata _metadata;
        private readonly Config _config;
        private readonly MetadataDialogMode _mode;

        public MetadataDialog(Metadata metadata, Config config,
            MetadataDialogMode mode = MetadataDialogMode.Edit)
        {
            _mode = mode;
            _metadata = metadata;
            _config = config;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/MetadataDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            foreach (var text in _dialogRoot.GetComponentsInChildren<Text>(true))
            {
                if (text.name != "DialogTitle") continue;
                _dialogTitleText = text;
                break;
            }

            foreach (var inputField in _dialogRoot.GetComponentsInChildren<InputField>())
            {
                switch (inputField.name)
                {
                    case "Title":
                        _titleInputField = inputField;
                        _titleInputField.text = metadata.Title;
                        break;
                    case "Description":
                        _descriptionInputField = inputField;
                        _descriptionInputField.text = metadata.Description;
                        break;
                    case "Expected":
                        _expectedInputField = inputField;
                        _expectedInputField.text = metadata.Expected;
                        break;
                    default:
                        Debug.LogError($"Unknown InputField: {inputField.name}");
                        break;
                }
            }

            foreach (var toggle in _dialogRoot.GetComponentsInChildren<Toggle>())
            {
                switch (toggle.name)
                {
                    case "RunAsAutomatedTest":
                        _runAsAutomatedTestToggle = toggle;
                        break;
                    default:
                        Debug.LogError($"Unknown Toggle: {toggle.name}");
                        break;
                }
            }

            foreach (var button in _dialogRoot.GetComponentsInChildren<Button>())
            {
                switch (button.name)
                {
                    case "SaveButton":
                        _saveButton = button;
                        break;
                    case "SaveAndReplayButton":
                        _saveAndReplayButton = button;
                        break;
                    case "CancelButton":
                        _cancelButton = button;
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }

            if (_saveAndReplayButton != null)
            {
                _saveAndReplayButton.gameObject.SetActive(_mode == MetadataDialogMode.New);
            }

            if (_dialogTitleText != null)
            {
                _dialogTitleText.text = HeaderTextFor(_mode);
            }
        }

        public void Dispose()
        {
            if (_dialogRoot == null)
            {
                return;
            }

            Object.Destroy(_dialogRoot);
        }

        public async UniTask<MetadataDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default)
        {
            var completionSource = new UniTaskCompletionSource<MetadataDialogResult>();

            _saveButton.onClick.RemoveAllListeners();
            _saveButton.onClick.AddListener(() =>
                completionSource.TrySetResult(MetadataDialogResult.Save));

            if (_saveAndReplayButton != null)
            {
                _saveAndReplayButton.onClick.RemoveAllListeners();
                _saveAndReplayButton.onClick.AddListener(() =>
                    completionSource.TrySetResult(MetadataDialogResult.SaveAndReplay));
            }

            _cancelButton.onClick.RemoveAllListeners();
            _cancelButton.onClick.AddListener(() =>
                HandleCancelAsync(completionSource, cancellationToken).Forget());

            _dialogRoot.SetActive(true);
            using (cancellationToken.Register(() =>
                       completionSource.TrySetCanceled(cancellationToken)))
            {
                var result = await completionSource.Task;

                if (result != MetadataDialogResult.Cancel)
                {
                    _metadata.Title = _titleInputField.text;
                    _metadata.Description = _descriptionInputField.text;
                    _metadata.Expected = _expectedInputField.text;
                    _metadata.RunAsAutomatedTest = _runAsAutomatedTestToggle.isOn;
                    await SaveMetadata(cancellationToken);
                }

                _dialogRoot.SetActive(false);
                return result;
            }
        }

        private async UniTaskVoid HandleCancelAsync(
            UniTaskCompletionSource<MetadataDialogResult> completionSource,
            CancellationToken cancellationToken)
        {
            try
            {
                if (_mode == MetadataDialogMode.New)
                {
                    using var confirmDialog = new ConfirmDialog(_config);
                    var confirmed = await confirmDialog.ShowDialogAsync("Discard captured data?", cancellationToken);
                    if (confirmed)
                    {
                        completionSource.TrySetResult(MetadataDialogResult.Cancel);
                    }
                    // if dismissed, leave completionSource unresolved → dialog stays open
                }
                else
                {
                    completionSource.TrySetResult(MetadataDialogResult.Cancel);
                }
            }
            catch (OperationCanceledException)
            {
                completionSource.TrySetCanceled(cancellationToken);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private static string HeaderTextFor(MetadataDialogMode mode) =>
            mode == MetadataDialogMode.New ? "Enter Metadata" : "Edit Metadata";

        private async UniTask SaveMetadata(CancellationToken cancellationToken)
        {
            var yaml = _config.SerializeToString(_metadata);
            var path = _config.MetadataPath;
            await File.WriteAllTextAsync(path, yaml, Encoding.UTF8, cancellationToken);
        }
    }
}
