using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.Kinopoisk
{
    public class RemoteImageUrlSanitizer
    {
        private readonly HttpClient _httpClient;

        public RemoteImageUrlSanitizer(HttpClient httpClient)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        }

        public async Task<string> SanitizeRemoteImageUrl(string url, CancellationToken cancellationToken = default)
        {
            if (!RemoteUrlGuard.TryNormalizeImageUrl(url, out var normalized))
                return null;

            if (normalized.Contains("no-poster", StringComparison.OrdinalIgnoreCase))
                return null;

            try
            {
                using var response = await SafeRemoteHttp.GetAsync(
                    _httpClient,
                    normalized,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken).ConfigureAwait(false);

                if ((int)response.StatusCode <= 299)
                {
                    var finalUrl = response.RequestMessage?.RequestUri?.AbsoluteUri ?? normalized;
                    if (finalUrl.Contains("no-poster", StringComparison.OrdinalIgnoreCase))
                        return null;
                    return RemoteUrlGuard.TryNormalizeImageUrl(finalUrl, out var allowedFinal) ? allowedFinal : normalized;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                // HttpClient timeout: keep the original allowed URL.
            }
            catch
            {
                // Keep the original allowed URL: Plex also leaves the poster in place if the probe fails.
            }

            return normalized;
        }
    }
}
