// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace Ukai.Backends.BigQuery
{
    [TestFixture]
    public class AccessTokenProviderCredentialTest
    {
        /// <summary>Spy that records how many times the provider delegate is invoked.</summary>
        private sealed class SpyAccessTokenProvider
        {
            public int CallCount { get; private set; }
            public string Token { get; set; } = "TOKEN-123";

            // async without await: Awaitable has no FromResult, and an AwaitableCompletionSource
            // would allocate per call.
#pragma warning disable CS1998
            public async Awaitable<string> GetTokenAsync(CancellationToken cancellationToken)
            {
                CallCount++;
                return Token;
            }
#pragma warning restore CS1998
        }

        [Test]
        [Category("Acceptance")]
        public async Task GetAccessTokenForRequestAsync_Always_ReturnsProviderToken()
        {
            var provider = new SpyAccessTokenProvider { Token = "PROVIDER-TOKEN" };
            var sut = new AccessTokenProviderCredential(provider.GetTokenAsync);

            var actual = await sut.GetAccessTokenForRequestAsync();

            Assert.That(actual, Is.EqualTo("PROVIDER-TOKEN"));
        }

        [Test]
        [Category("Acceptance")]
        public async Task GetAccessTokenForRequestAsync_CalledTwice_InvokesProviderEachCall()
        {
            var provider = new SpyAccessTokenProvider();
            var sut = new AccessTokenProviderCredential(provider.GetTokenAsync);

            await sut.GetAccessTokenForRequestAsync();
            await sut.GetAccessTokenForRequestAsync();

            Assert.That(provider.CallCount, Is.EqualTo(2),
                "the provider must not cache; it is invoked on every request");
        }

        [Test]
        [Category("Acceptance")]
        public async Task InterceptAsync_Always_SetsBearerAuthorizationHeader()
        {
            var provider = new SpyAccessTokenProvider { Token = "PROVIDER-TOKEN" };
            var sut = new AccessTokenProviderCredential(provider.GetTokenAsync);
            using var request = new HttpRequestMessage();

            await sut.InterceptAsync(request, CancellationToken.None);

            Assert.That(request.Headers.Authorization, Is.Not.Null);
            Assert.That(request.Headers.Authorization!.ToString(), Is.EqualTo("Bearer PROVIDER-TOKEN"));
        }
    }
}
