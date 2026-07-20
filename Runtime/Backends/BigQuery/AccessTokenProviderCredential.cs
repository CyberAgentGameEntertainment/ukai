// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Http;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// Adapts a game-title supplied access-token provider to the Google auth stack.
    /// The provider is invoked per request; caching/refresh policy is the provider's responsibility.
    /// </summary>
    public sealed class AccessTokenProviderCredential : ICredential, IHttpExecuteInterceptor
    {
        public AccessTokenProviderCredential(Func<CancellationToken, UniTask<string>> accessTokenProvider)
        {
        }

        /// <inheritdoc/>
        public void Initialize(ConfigurableHttpClient httpClient)
        {
        }

        /// <inheritdoc/>
        public Task<string> GetAccessTokenForRequestAsync(string? authUri = null,
            CancellationToken cancellationToken = default) => Task.FromResult<string>(null!);

        /// <inheritdoc/>
        public Task InterceptAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
