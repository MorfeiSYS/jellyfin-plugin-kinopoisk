using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KinopoiskUnofficialInfo.ApiClient.Tests
{
    public class KinopoiskApiClientSearchTests
    {
        private const string Spring400 = "{\"message\":\"Status code '-1' should be a three-digit positive integer\"}";
        private const string SearchOk = "{\"keyword\":\"Отпуск на двоих\",\"pagesCount\":1,\"searchFilmsCountResult\":1,\"films\":[{\"filmId\":5145598,\"nameRu\":\"Отпуск на двоих\",\"nameEn\":\"People We Meet on Vacation\",\"type\":\"FILM\",\"year\":\"2026\"}]}";
        private const string FiltersOk = "{\"total\":1,\"totalPages\":1,\"items\":[{\"kinopoiskId\":5145598,\"nameRu\":\"Отпуск на двоих\",\"nameOriginal\":\"People We Meet on Vacation\",\"type\":\"FILM\",\"year\":2026,\"ratingKinopoisk\":7.0}]}";

        [Fact]
        public async Task SearchByKeyword_RetriesSpring400_ThenSucceeds()
        {
            var handler = new QueueHandler();
            handler.Enqueue(HttpStatusCode.BadRequest, Spring400);
            handler.Enqueue(HttpStatusCode.OK, SearchOk);

            var client = CreateClient(handler);
            var res = await client.SearchByKeyword("Отпуск на двоих");

            Assert.Equal(5145598, Assert.Single(res.Films).FilmId);
            Assert.Equal(2, handler.RequestCount);
            Assert.Contains("page=1", handler.Urls[0]);
            Assert.Contains("/api/v2.1/films/search-by-keyword", handler.Urls[0]);
        }

        [Fact]
        public async Task SearchByKeyword_FallsBackToV22_WhenSearchEndpointKeepsFailing()
        {
            var handler = new QueueHandler();
            handler.Enqueue(HttpStatusCode.BadRequest, Spring400);
            handler.Enqueue(HttpStatusCode.BadRequest, Spring400);
            handler.Enqueue(HttpStatusCode.BadRequest, Spring400);
            handler.Enqueue(HttpStatusCode.OK, FiltersOk);

            var client = CreateClient(handler);
            var res = await client.SearchByKeyword("Отпуск на двоих");

            var film = Assert.Single(res.Films);
            Assert.Equal(5145598, film.FilmId);
            Assert.Equal("2026", film.Year);
            Assert.Equal("People We Meet on Vacation", film.NameEn);
            Assert.Contains("/api/v2.2/films?keyword=", handler.Urls[handler.Urls.Count - 1]);
        }

        private static KinopoiskApiClient CreateClient(QueueHandler handler)
            => new(NullLogger<KinopoiskApiClient>.Instance, new StubFactory(handler));

        private sealed class StubFactory : IKinopoiskHttpClientFactory
        {
            private readonly HttpMessageHandler _handler;

            public StubFactory(HttpMessageHandler handler) => _handler = handler;

            public HttpClient CreateKinopoiskApiClient(bool allowAutoRedirect = false)
                => new HttpClient(_handler, disposeHandler: false);
        }

        private sealed class QueueHandler : HttpMessageHandler
        {
            private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new();

            public int RequestCount { get; private set; }
            public List<string> Urls { get; } = new();

            public void Enqueue(HttpStatusCode status, string body)
                => _responses.Enqueue((status, body));

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Urls.Add(request.RequestUri?.ToString() ?? string.Empty);
                if (_responses.Count == 0)
                    throw new InvalidOperationException("No stubbed response left.");

                var next = _responses.Dequeue();
                return Task.FromResult(new HttpResponseMessage(next.Status)
                {
                    Content = new StringContent(next.Body, Encoding.UTF8, "application/json"),
                    RequestMessage = request
                });
            }
        }
    }
}
