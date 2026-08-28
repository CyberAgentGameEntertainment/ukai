// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Internals;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    /// <summary>
    /// Lets the user enter and register this device's display name.
    /// </summary>
    internal sealed class DeviceNameDialog : IDisposable
    {
        private readonly GameObject _dialogRoot;
        private readonly InputField _deviceNameInputField = null!;
        private readonly Button _saveButton = null!;
        private readonly Button _cancelButton = null!;

        private readonly Config _config;
        private readonly bool _hasBackend;

        public DeviceNameDialog(Config config)
        {
            _config = config;
            _hasBackend = _config.Backend != null;

            var canvas = UkaiCanvas.GetInstance(_config.CanvasSortingOrder).CanvasRoot!;
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/DeviceNameDialog");
            _dialogRoot = Object.Instantiate(prefab!, canvas.transform, false);

            foreach (var inputField in ComponentSearchBuffer<InputField>.GetComponentsInChildren(_dialogRoot))
            {
                switch (inputField.name)
                {
                    case "DeviceName":
                        _deviceNameInputField = inputField;
                        break;
                    default:
                        Debug.LogError($"Unknown InputField: {inputField.name}");
                        break;
                }
            }

            foreach (var button in ComponentSearchBuffer<Button>.GetComponentsInChildren(_dialogRoot))
            {
                switch (button.name)
                {
                    case "SaveButton":
                        _saveButton = button;
                        break;
                    case "CancelButton":
                        _cancelButton = button;
                        break;
                    default:
                        Debug.LogError($"Unknown Button: {button.name}");
                        break;
                }
            }

            SetButtonsInteractable(true);
        }

        public void Dispose()
        {
            if (_dialogRoot == null)
            {
                return;
            }

            Object.Destroy(_dialogRoot);
        }

        public async UniTask<DeviceNameDialogResult> ShowDialogAsync(CancellationToken cancellationToken = default)
        {
            var completionSource = new UniTaskCompletionSource<DeviceNameDialogResult>();

            _saveButton.onClick.RemoveAllListeners();
            _saveButton.onClick.AddListener(() => HandleSaveAsync(completionSource, cancellationToken).Forget());

            _cancelButton.onClick.RemoveAllListeners();
            _cancelButton.onClick.AddListener(() =>
                completionSource.TrySetResult(DeviceNameDialogResult.Cancel));

            _dialogRoot.SetActive(true);
            using (cancellationToken.Register(() => completionSource.TrySetCanceled(cancellationToken)))
            {
                try
                {
                    await InitializeDeviceNameInputAsync(cancellationToken);
                    return await completionSource.Task;
                }
                finally
                {
                    _dialogRoot.SetActive(false);
                }
            }
        }

        private async UniTask InitializeDeviceNameInputAsync(CancellationToken cancellationToken)
        {
            SetButtonsInteractable(false);
            try
            {
                var map = await _config.DeviceNames.GetAsync(_config.Backend, cancellationToken);
                var mappedName = DeviceNameMapCache.FindName(map, SystemInfo.deviceUniqueIdentifier);
                _deviceNameInputField.text =
                    string.IsNullOrEmpty(mappedName) ? SystemInfo.deviceName : mappedName;
            }
            finally
            {
                SetButtonsInteractable(true);
            }
        }

        private async UniTaskVoid HandleSaveAsync(
            UniTaskCompletionSource<DeviceNameDialogResult> completionSource,
            CancellationToken cancellationToken)
        {
            SetButtonsInteractable(false);
            try
            {
                var deviceName = _deviceNameInputField.text;
                await _config.Backend!.RegisterDeviceNameAsync(deviceName, cancellationToken);

                // Reflect the just-registered name into the shared cache so later showings and the
                // list views see it without another round trip.
                _config.DeviceNames.Set(SystemInfo.deviceUniqueIdentifier, deviceName);

                completionSource.TrySetResult(DeviceNameDialogResult.Save);
            }
            catch (OperationCanceledException)
            {
                completionSource.TrySetCanceled(cancellationToken);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await ErrorDialog.ShowAsync(_config, "Failed to register device name.", e, cancellationToken);
                completionSource.TrySetResult(DeviceNameDialogResult.Save);
            }
            finally
            {
                SetButtonsInteractable(true);
            }
        }

        private void SetButtonsInteractable(bool interactable)
        {
            // Opened directly from a menu now, so Backend may be unset; Save would NRE via
            // _config.Backend! in HandleSaveAsync, so keep it disabled in that case.
            _saveButton.interactable = interactable && _hasBackend;
            _cancelButton.interactable = interactable;
        }
    }
}
