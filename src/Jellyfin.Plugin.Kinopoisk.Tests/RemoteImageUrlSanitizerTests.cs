using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Jellyfin.Plugin.Kinopoisk.Tests
{
    public class RemoteImageUrlSanitizerTests : IDisposable
    {
        public RemoteImageUrlSanitizerTests()
        {
            RemoteUrlGuard.RemoteTargetChecker = (_, _) => Task.FromResult(true);
        }

        public void Dispose()
        {
            RemoteUrlGuard.RemoteTargetChecker = null;
        }

        [Fact]
        public async Task SanitizeRemoteImageUrlDisposesRequestAndResponse()
        {
            using var handler = new TrackingHandler();
            using var httpClient = new HttpClient(handler);

            var sanitizer = new RemoteImageUrlSanitizer(httpClient);

            var result = await sanitizer.SanitizeRemoteImageUrl(
                "https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg");

            Assert.Equal("https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg", result);
            Assert.True(handler.RequestContent.IsDisposed);
            Assert.True(handler.ResponseContent.IsDisposed);
        }

        [Fact]
        public async Task SanitizeRemoteImageUrlRejectsUnknownHost()
        {
            using var handler = new TrackingHandler();
            using var httpClient = new HttpClient(handler);
            var sanitizer = new RemoteImageUrlSanitizer(httpClient);

            var result = await sanitizer.SanitizeRemoteImageUrl("https://example.com/image.jpg");

            Assert.Null(result);
            Assert.False(handler.WasCalled);
        }

        [Fact]
        public async Task SanitizeRemoteImageUrlRejectsRedirectToInternalHost()
        {
            using var handler = new RedirectHandler("http://127.0.0.1/secret");
            using var httpClient = new HttpClient(handler);
            var sanitizer = new RemoteImageUrlSanitizer(httpClient);

            var result = await sanitizer.SanitizeRemoteImageUrl(
                "https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg");

            Assert.Equal("https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg", result);
        }

        [Fact]
        public async Task SanitizeRemoteImageUrlKeepsAllowedUrlWhenProbeTimesOut()
        {
            using var handler = new TimeoutHandler();
            using var httpClient = new HttpClient(handler);
            var sanitizer = new RemoteImageUrlSanitizer(httpClient);

            var result = await sanitizer.SanitizeRemoteImageUrl(
                "https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg");

            Assert.Equal("https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg", result);
        }

        [Fact]
        public async Task SanitizeRemoteImageUrlKeepsAllowedUrlWhenProbeFails()
        {
            using var handler = new StatusHandler(HttpStatusCode.NotFound);
            using var httpClient = new HttpClient(handler);
            var sanitizer = new RemoteImageUrlSanitizer(httpClient);

            var result = await sanitizer.SanitizeRemoteImageUrl(
                "https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg");

            Assert.Equal("https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg", result);
        }

        private sealed class TrackingHandler : HttpMessageHandler
        {
            public bool WasCalled { get; private set; }

            public TrackingContent RequestContent { get; } = new TrackingContent();

            public TrackingContent ResponseContent { get; } = new TrackingContent();

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                WasCalled = true;
                request.Content = RequestContent;

                return Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = ResponseContent,
                        RequestMessage = request
                    });
            }
        }

        private sealed class TimeoutHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                throw new TaskCanceledException(
                    "The request was canceled due to the configured HttpClient.Timeout of 30 seconds elapsing.",
                    new TimeoutException());
            }
        }

        private sealed class StatusHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _statusCode;

            public StatusHandler(HttpStatusCode statusCode)
            {
                _statusCode = statusCode;
            }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(new HttpResponseMessage(_statusCode) { RequestMessage = request });
            }
        }

        private sealed class RedirectHandler : HttpMessageHandler
        {
            private readonly string _location;

            public RedirectHandler(string location)
            {
                _location = location;
            }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                var response = new HttpResponseMessage(HttpStatusCode.Found);
                response.Headers.Location = new Uri(_location);
                return Task.FromResult(response);
            }
        }

        private sealed class TrackingContent : HttpContent
        {
            public bool IsDisposed { get; private set; }

            protected override Task SerializeToStreamAsync(
                Stream stream,
                TransportContext context)
            {
                return Task.CompletedTask;
            }

            protected override bool TryComputeLength(out long length)
            {
                length = 0;
                return true;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    IsDisposed = true;
                }

                base.Dispose(disposing);
            }
        }
    }
}
