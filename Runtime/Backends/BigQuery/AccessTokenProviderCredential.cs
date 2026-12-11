// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Http;
using UnityEngine;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// Adapts a game-title supplied access-token provider to the Google auth stack.
    /// The provider is invoked per request; caching/refresh policy is the provider's responsibility.
    /// </summary>
    public sealed class AccessTokenProviderCredential : ICredential, IHttpExecuteInterceptor
    {
        private readonly Func<CancellationToken, Awaitable<string>> _accessTokenProvider;

        public AccessTokenProviderCredential(Func<CancellationToken, Awaitable<string>> accessTokenProvider)
        {
            _accessTokenProvider = accessTokenProvider;
        }

        /// <inheritdoc/>
        public void Initialize(ConfigurableHttpClient httpClient)
        {
            httpClient.MessageHandler.AddExecuteInterceptor(this);
        }

        /// <inheritdoc/>
        public async Task<string> GetAccessTokenForRequestAsync(string? authUri = null,
            CancellationToken cancellationToken = default) => await _accessTokenProvider(cancellationToken);

        /// <inheritdoc/>
        public async Task InterceptAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var token = await _accessTokenProvider(cancellationToken);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }
}
