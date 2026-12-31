using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KinopoiskUnofficialInfo.ApiClient.Tests
{
    public class KinopoiskApiClientDistributionTests
    {
        [Fact]
        public async Task GetDistributions_ParsesNullSubTypeAndCountry()
        {
            const string json = @"{
              ""total"": 2,
              ""items"": [
                { ""type"": ""ALL"", ""subType"": ""DVD"", ""date"": ""2009-06-15"", ""reRelease"": false, ""country"": null, ""companies"": [{ ""name"": ""CP-Digital"" }] },
                { ""type"": ""PREMIERE"", ""subType"": null, ""date"": ""2007-12-14"", ""reRelease"": false, ""country"": { ""country"": ""США"" }, ""companies"": [] }
              ]
            }";

            var handler = new FixedHandler(json);
            var client = new KinopoiskApiClient(NullLogger<KinopoiskApiClient>.Instance, new StubFactory(handler));
            var res = await client.GetDistributions(195524);

            Assert.Equal(2, res.Items.Count);
            Assert.Equal(DistributionType.PREMIERE, res.Items.Last().Type);
            Assert.Equal("США", res.Items.Last().Country.Country1);
            Assert.Equal("CP-Digital", res.Items.First().Companies.Single().Name);
        }

        private sealed class StubFactory : IKinopoiskHttpClientFactory
        {
            private readonly HttpMessageHandler _handler;
            public StubFactory(HttpMessageHandler handler) => _handler = handler;
            public HttpClient CreateKinopoiskApiClient(bool allowAutoRedirect = false)
                => new HttpClient(_handler, disposeHandler: false);
        }

        private sealed class FixedHandler : HttpMessageHandler
        {
            private readonly string _body;
            public FixedHandler(string body) => _body = body;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(_body, Encoding.UTF8, "application/json"),
                    RequestMessage = request
                });
        }
    }
}
