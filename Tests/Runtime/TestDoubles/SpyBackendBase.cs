// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Datastore;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// <see cref="BackendBase"/> test double that exposes the protected transport primitives as spy points,
    /// so the <see cref="BackendBase"/> template-method logic (upload/download orchestration) can be verified
    /// without a real transport.
    /// </summary>
    public sealed class SpyBackendBase : BackendBase
    {
        public bool WasUploadCaptureDataAsyncCalled { get; private set; }
        public Metadata? UploadedMetadata { get; private set; }
        public string? UploadedMetadataYaml { get; private set; }
        public string? UploadedCaptureYaml { get; private set; }
        public Exception? UploadCaptureDataAsyncException { get; set; }

        public bool WasFetchCaptureDataAsyncCalled { get; private set; }
        public string FetchCaptureYamlResult { get; set; } = string.Empty;
        public string FetchMetadataYamlResult { get; set; } = string.Empty;

        public override UniTask<IReadOnlyList<Metadata>> SearchAsync(string query,
            string? deviceUniqueIdentifier = null, CancellationToken cancellationToken = default) =>
            UniTask.FromResult<IReadOnlyList<Metadata>>(Array.Empty<Metadata>());

        public override UniTask DeleteAsync(Metadata metadata, CancellationToken cancellationToken = default) =>
            UniTask.CompletedTask;

        public override UniTask<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>
            FetchDeviceNameMapAsync(CancellationToken cancellationToken = default) =>
            UniTask.FromResult<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>(
                Array.Empty<(string, string)>());

        public override UniTask RegisterDeviceNameAsync(string deviceName,
            CancellationToken cancellationToken = default) => UniTask.CompletedTask;

        protected override UniTask UploadCaptureDataAsync(Metadata metadata, string metadataYaml,
            string? captureYaml, CancellationToken cancellationToken)
        {
            WasUploadCaptureDataAsyncCalled = true;
            UploadedMetadata = metadata;
            UploadedMetadataYaml = metadataYaml;
            UploadedCaptureYaml = captureYaml;

            if (UploadCaptureDataAsyncException != null)
            {
                throw UploadCaptureDataAsyncException;
            }

            return UniTask.CompletedTask;
        }

        protected override UniTask<(string CaptureYaml, string MetadataYaml)> FetchCaptureDataAsync(
            Metadata metadata, CancellationToken cancellationToken)
        {
            WasFetchCaptureDataAsyncCalled = true;
            return UniTask.FromResult((FetchCaptureYamlResult, FetchMetadataYamlResult));
        }
    }
}
