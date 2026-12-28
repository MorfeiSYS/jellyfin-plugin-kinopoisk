using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.Kinopoisk
{
    public static class SafeRemoteHttp
    {
        private const int MaxRedirects = 5;
        private const long MaxImageBytes = 20L * 1024 * 1024;

        public static async Task<HttpResponseMessage> GetAsync(
            HttpClient httpClient,
            string url,
            HttpCompletionOption completionOption,
            CancellationToken cancellationToken,
            Action<HttpRequestMessage> configureRequest = null)
        {
            if (httpClient is null)
                throw new ArgumentNullException(nameof(httpClient));

            if (!RemoteUrlGuard.TryNormalizeImageUrl(url, out var currentUrl))
                throw new InvalidOperationException("Remote image URL is not allowed.");

            for (var hop = 0; hop <= MaxRedirects; hop++)
            {
                var uri = new Uri(currentUrl);
                if (!await RemoteUrlGuard.IsSafeRemoteTarget(uri, cancellationToken).ConfigureAwait(false))
                    throw new InvalidOperationException("Remote image host resolved to a blocked address.");

                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                configureRequest?.Invoke(request);
                var response = await httpClient.SendAsync(request, completionOption, cancellationToken).ConfigureAwait(false);

                if (!IsRedirect(response.StatusCode) || response.Headers.Location is null)
                {
                    if (response.Content?.Headers?.ContentLength is long length && length > MaxImageBytes)
                    {
                        response.Dispose();
                        throw new InvalidOperationException("Remote image exceeds size limit.");
                    }

                    return response;
                }

                var next = response.Headers.Location.IsAbsoluteUri
                    ? response.Headers.Location
                    : new Uri(uri, response.Headers.Location);
                response.Dispose();

                if (!RemoteUrlGuard.TryNormalizeImageUrl(next.AbsoluteUri, out currentUrl))
                    throw new InvalidOperationException("Remote image redirect target is not allowed.");
            }

            throw new InvalidOperationException("Too many remote image redirects.");
        }

        private static bool IsRedirect(HttpStatusCode statusCode)
        {
            var code = (int)statusCode;
            return code == 301 || code == 302 || code == 303 || code == 307 || code == 308;
        }
    }
}
