using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KinopoiskUnofficialInfo.ApiClient.Tests
{
    public class KinopoiskApiClientStaffTests
    {
        [Fact]
        public async Task GetStaff_ReturnsEmpty_WhenApiResponds404()
        {
            var handler = new StatusHandler(HttpStatusCode.NotFound, "[]");
            var client = new KinopoiskApiClient(NullLogger<KinopoiskApiClient>.Instance, new StubFactory(handler));

            var staff = await client.GetStaff(1280358);

            Assert.NotNull(staff);
            Assert.Empty(staff);
            Assert.Equal(1, handler.RequestCount);
        }

        private sealed class StubFactory : IKinopoiskHttpClientFactory
        {
            private readonly HttpMessageHandler _handler;
            public StubFactory(HttpMessageHandler handler) => _handler = handler;
            public HttpClient CreateKinopoiskApiClient(bool allowAutoRedirect = false)
                => new HttpClient(_handler, disposeHandler: false);
        }

        private sealed class StatusHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _status;
            private readonly string _body;

            public StatusHandler(HttpStatusCode status, string body)
            {
                _status = status;
                _body = body;
            }

            public int RequestCount { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                return Task.FromResult(new HttpResponseMessage(_status)
                {
                    Content = new StringContent(_body),
                    RequestMessage = request
                });
            }
        }
    }
}
