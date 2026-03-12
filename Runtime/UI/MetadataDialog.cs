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
        private readonly InputField _titleInputField;
        private readonly InputField _descriptionInputField;
        private readonly InputField _expectedInputField;
        private readonly Toggle _runAsAutomatedTestToggle;
        private readonly Button _closeButton;
        private readonly Button _uploadButton;

        private readonly Metadata _metadata;
        private readonly Config _config;

        public MetadataDialog(Metadata metadata, Config config)
        {
            _metadata = metadata;
            _config = config;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/MetadataDialog");
            _dialogRoot = Object.Instantiate(prefab, canvas.transform, false);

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
                    case "CloseButton":
                        _closeButton = button;
                        break;
                    case "UploadButton":
                        _uploadButton = button;
                        _uploadButton.interactable = _config.UploadCaptureDataAsync != null;
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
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

        public async UniTask ShowDialogAsync(CancellationToken cancellationToken = default)
        {
            var completionSource = new UniTaskCompletionSource();
            var requestUpload = false;

            _uploadButton.onClick.RemoveAllListeners();
            _uploadButton.onClick.AddListener(() =>
            {
                requestUpload = true;
                completionSource.TrySetResult();
            });

            _closeButton.onClick.RemoveAllListeners();
            _closeButton.onClick.AddListener(() =>
            {
                requestUpload = false;
                completionSource.TrySetResult();
            });

            _dialogRoot.SetActive(true);
            await completionSource.Task;
            _dialogRoot.SetActive(false);

            // write metadata
            _metadata.Title = _titleInputField.text;
            _metadata.Description = _descriptionInputField.text;
            _metadata.Expected = _expectedInputField.text;
            _metadata.RunAsAutomatedTest = _runAsAutomatedTestToggle.isOn;
            await SaveMetadata(cancellationToken);

            // upload if requested
            if (requestUpload)
            {
                await _config.UploadCaptureDataAsync.Invoke(_config);
            }
        }

        private async UniTask SaveMetadata(CancellationToken cancellationToken)
        {
            var yaml = _config.GetOrCreateSerializer().Serialize(_metadata);
            var path = _config.MetadataPath;
            await File.WriteAllTextAsync(path, yaml, Encoding.UTF8, cancellationToken);
        }
    }
}
