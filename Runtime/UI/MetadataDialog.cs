#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Datastore;
using Ukai.Internals;
using Ukai.UI.Common;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    internal sealed class MetadataDialog : IDisposable
    {
        private readonly GameObject _dialogRoot;
        private readonly InputField _titleInputField;
        private readonly InputField _descriptionInputField;
        private readonly Toggle _uploadToggle;
        private readonly Button _saveButton;
        private readonly Button _saveAndReplayButton;
        private readonly Button _cancelButton;
        private readonly Text _dialogTitleText;

        private readonly Metadata _metadata;
        private readonly Config _config;
        private readonly MetadataDialogMode _mode;

        private readonly List<string> _tags;
        private readonly TagFlow _tagFlow;

        public MetadataDialog(Metadata metadata, Config config,
            MetadataDialogMode mode = MetadataDialogMode.Edit)
        {
            _mode = mode;
            _metadata = metadata;
            _config = config;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/MetadataDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            var view = _dialogRoot.GetComponent<MetadataDialogView>();
            _dialogTitleText = view.DialogTitleText;
            _titleInputField = view.TitleInputField;
            _titleInputField.text = metadata.Title;
            _descriptionInputField = view.DescriptionInputField;
            _descriptionInputField.text = metadata.Description;
            _uploadToggle = view.UploadToggle;
            _saveButton = view.SaveButton;
            _saveAndReplayButton = view.SaveAndReplayButton;
            _cancelButton = view.CancelButton;

            _saveAndReplayButton.gameObject.SetActive(_mode == MetadataDialogMode.New);
            _dialogTitleText.text = HeaderTextFor(_mode);

            var hasBackend = _config.Backend != null;
            _uploadToggle.gameObject.SetActive(hasBackend);
            if (hasBackend)
            {
                _uploadToggle.isOn = _metadata.Uploaded;
                // Locked ON for already-uploaded data: edits must always sync back to the backend,
                // otherwise the local copy would silently diverge from the uploaded one.
                _uploadToggle.interactable = !_metadata.Uploaded;
            }

            _tags = metadata.Tags != null ? new List<string>(metadata.Tags) : new List<string>();
            _tagFlow = TagFlow.AttachTo(_dialogRoot);
        }

        public void Dispose()
        {
            if (_dialogRoot == null)
            {
                return;
            }

            _tagFlow.Dispose();
            Object.Destroy(_dialogRoot);
        }

        public async UniTask<MetadataDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default)
        {
            var completionSource = new UniTaskCompletionSource<MetadataDialogResult>();

            _tagFlow.TagClicked = tag => HandleTagClickedAsync(tag, cancellationToken).Forget();
            _tagFlow.AddRequested = () =>
                AddTagDialog.ShowAndApplyAsync(_config, _tags, _tagFlow, cancellationToken).Forget();

            _tagFlow.Render(_tags);

            _saveButton.onClick.RemoveAllListeners();
            _saveButton.onClick.AddListener(() =>
            {
                DisableActionButtonsIfUploading();
                completionSource.TrySetResult(MetadataDialogResult.Save);
            });

            _saveAndReplayButton.onClick.RemoveAllListeners();
            _saveAndReplayButton.onClick.AddListener(() =>
            {
                DisableActionButtonsIfUploading();
                completionSource.TrySetResult(MetadataDialogResult.SaveAndReplay);
            });

            _cancelButton.onClick.RemoveAllListeners();
            _cancelButton.onClick.AddListener(() =>
                HandleCancelAsync(completionSource, cancellationToken).Forget());

            using (cancellationToken.Register(() =>
                       completionSource.TrySetCanceled(cancellationToken)))
            {
                var result = await completionSource.Task;

                if (result != MetadataDialogResult.Cancel)
                {
                    _metadata.Title = _titleInputField.text;
                    _metadata.Description = _descriptionInputField.text;
                    // A copy: later _tags mutations (from a subsequent dialog open) must not alias
                    // the metadata already saved to disk. null (not []) for an empty list so the YAML
                    // round-trips to the same null the deserializer produces for a missing key.
                    _metadata.Tags = _tags.Count > 0 ? new List<string>(_tags) : null;
                    await SaveMetadataAsync(cancellationToken);

                    if (_uploadToggle.isOn)
                    {
                        await HandleUploadAsync(cancellationToken);
                    }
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

        private void DisableActionButtonsIfUploading()
        {
            if (_uploadToggle.isOn)
            {
                SetActionButtonsInteractable(false);
            }
        }

        private async UniTask HandleUploadAsync(CancellationToken cancellationToken)
        {
            // SaveMetadataAsync awaits a raw Task (File.WriteAllTextAsync); its continuation is not
            // guaranteed to resume on the main thread, but everything below touches Unity UI objects.
            await UniTask.SwitchToMainThread();

            try
            {
                if (BackendRules.IsCapturedByOtherDevice(_metadata, SystemInfo.deviceUniqueIdentifier))
                {
                    using var confirmDialog = new ConfirmDialog(_config);
                    var confirmed = await confirmDialog.ShowDialogAsync(
                        "This capture data was recorded on another device. Overwrite the uploaded data?",
                        cancellationToken);
                    if (!confirmed)
                    {
                        return;
                    }
                }

                await CaptureDataTransfer.UploadAsync(_config.Backend!, _metadata, _config.FilePath, cancellationToken);

                // Best-effort: mirrors what the backend now knows. GetAsync populates the cache first --
                // Add() is a no-op on an unpopulated cache (the eventual fetch would already include
                // these tags), so a cache that has never been queried yet needs this fetch to make the
                // subsequent Add() take effect.
                await _config.TagCandidates.GetAsync(_config.Backend, cancellationToken);
                _config.TagCandidates.Add(_tags);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                (_config.Logger ?? Debug.unityLogger).LogException(e);
                await ErrorDialog.ShowAsync(_config, "Failed to upload capture data.", e, cancellationToken);
            }
            finally
            {
                SetActionButtonsInteractable(true);
            }
        }

        private void SetActionButtonsInteractable(bool interactable)
        {
            _saveButton.interactable = interactable;
            _cancelButton.interactable = interactable;
            _saveAndReplayButton.interactable = interactable;

            _tagFlow.SetInteractable(interactable);
        }

        private async UniTask SaveMetadataAsync(CancellationToken cancellationToken)
        {
            var yaml = _config.SerializeToString(_metadata);
            var path = _config.MetadataPath;
            await File.WriteAllTextAsync(path, yaml, Encoding.UTF8, cancellationToken);
        }

        /// <summary>Handles a click on an assigned tag: confirm, then remove.</summary>
        private async UniTaskVoid HandleTagClickedAsync(string tag, CancellationToken cancellationToken)
        {
            try
            {
                using var confirmDialog = new ConfirmDialog(_config);
                var confirmed = await confirmDialog.ShowDialogAsync($"Remove tag \"{tag}\"?", cancellationToken);
                if (confirmed)
                {
                    _tags.Remove(tag);
                    _tagFlow.Render(_tags);
                }
            }
            catch (OperationCanceledException)
            {
                // silently exit on cancellation
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
