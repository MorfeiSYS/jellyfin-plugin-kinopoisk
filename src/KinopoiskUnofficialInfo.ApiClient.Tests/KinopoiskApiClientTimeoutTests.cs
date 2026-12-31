using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KinopoiskUnofficialInfo.ApiClient.Tests
{
    public class KinopoiskApiClientTimeoutTests
    {
        [Fact]
        public async Task GetSeasons_RetriesTimeout_ThenSucceeds()
        {
            var handler = new TimeoutThenOkHandler("{\"total\":0,\"items\":[]}");
            var client = new KinopoiskApiClient(NullLogger<KinopoiskApiClient>.Instance, new StubFactory(handler));

            var seasons = await client.GetSeasons(243595);

            Assert.NotNull(seasons);
            Assert.Equal(2, handler.RequestCount);
        }

        [Fact]
        public async Task GetImages_RetriesTimeout_ThenSucceeds()
        {
            var handler = new TimeoutThenOkHandler("{\"total\":0,\"totalPages\":1,\"items\":[]}");
            var client = new KinopoiskApiClient(NullLogger<KinopoiskApiClient>.Instance, new StubFactory(handler));

            var images = await client.GetImages(533103, "STILL", 1);

            Assert.NotNull(images);
            Assert.Equal(2, handler.RequestCount);
        }

        private sealed class StubFactory : IKinopoiskHttpClientFactory
        {
            private readonly HttpMessageHandler _handler;

            public StubFactory(HttpMessageHandler handler) => _handler = handler;

            public HttpClient CreateKinopoiskApiClient(bool allowAutoRedirect = false)
                => new HttpClient(_handler, disposeHandler: false);
        }

        private sealed class TimeoutThenOkHandler : HttpMessageHandler
        {
            private readonly string _body;

            public TimeoutThenOkHandler(string body) => _body = body;

            public int RequestCount { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                if (RequestCount == 1)
                    throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 30 seconds elapsing.", new TimeoutException());

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(_body)
                });
            }
        }
    }
}
