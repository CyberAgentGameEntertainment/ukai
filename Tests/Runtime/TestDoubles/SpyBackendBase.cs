// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Backends;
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
        public string? UploadedCaptureRawYaml { get; private set; }
        public string? UploadedMetadataRawYaml { get; private set; }
        public Exception? UploadCaptureDataAsyncException { get; set; }

        public string FetchCaptureRawYamlResult { get; set; } = string.Empty;
        public string FetchMetadataRawYamlResult { get; set; } = string.Empty;

        public bool WasRegisterTagCandidatesAsyncCalled { get; private set; }
        public IReadOnlyList<string>? RegisteredTagCandidates { get; private set; }
        public Exception? RegisterTagCandidatesAsyncException { get; set; }

        public override UniTask<IReadOnlyList<Metadata>> SearchAsync(SearchQuery query,
            CancellationToken cancellationToken = default) =>
            UniTask.FromResult<IReadOnlyList<Metadata>>(Array.Empty<Metadata>());

        public override UniTask DeleteAsync(Metadata metadata, CancellationToken cancellationToken = default) =>
            UniTask.CompletedTask;

        public override UniTask<IReadOnlyList<string>> FetchTagCandidatesAsync(
            CancellationToken cancellationToken = default) =>
            UniTask.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        public override UniTask RegisterTagCandidatesAsync(IReadOnlyList<string> tags,
            CancellationToken cancellationToken = default)
        {
            WasRegisterTagCandidatesAsyncCalled = true;
            RegisteredTagCandidates = tags;

            if (RegisterTagCandidatesAsyncException != null)
            {
                throw RegisterTagCandidatesAsyncException;
            }

            return UniTask.CompletedTask;
        }

        public override UniTask<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>
            FetchDeviceNameMapAsync(CancellationToken cancellationToken = default) =>
            UniTask.FromResult<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>(
                Array.Empty<(string, string)>());

        public override UniTask RegisterDeviceNameAsync(string deviceName,
            CancellationToken cancellationToken = default) => UniTask.CompletedTask;

        protected override UniTask UploadCaptureDataAsync(Metadata metadata, string metadataRawYaml,
            string? captureRawYaml, CancellationToken cancellationToken)
        {
            WasUploadCaptureDataAsyncCalled = true;
            UploadedMetadata = metadata;
            UploadedCaptureRawYaml = captureRawYaml;
            UploadedMetadataRawYaml = metadataRawYaml;

            if (UploadCaptureDataAsyncException != null)
            {
                throw UploadCaptureDataAsyncException;
            }

            return UniTask.CompletedTask;
        }

        protected override UniTask<(string CaptureRawYaml, string MetadataRawYaml)> FetchCaptureDataAsync(
            Metadata metadata, CancellationToken cancellationToken) =>
            UniTask.FromResult((FetchCaptureRawYamlResult, FetchMetadataRawYamlResult));
    }
}
