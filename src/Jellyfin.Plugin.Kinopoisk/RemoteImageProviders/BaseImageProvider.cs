using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;

namespace Jellyfin.Plugin.Kinopoisk.MetadataProviders
{
    public abstract class BaseImageProvider : IRemoteImageProvider
    {
        private readonly IHttpClientFactory _httpClientFactory;

        protected BaseImageProvider(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        }

        public abstract string Name { get; }

        public abstract bool Supports(BaseItem item);

        public async Task<HttpResponseMessage> GetImageResponse(string url, CancellationToken cancellationToken)
        {
            return await _httpClientFactory.CreateClient(Constants.HttpClientMetadata).GetAsync(url, cancellationToken);
        }

        public abstract Task<IEnumerable<RemoteImageInfo>> GetImages(BaseItem item, CancellationToken cancellationToken);

        public abstract IEnumerable<ImageType> GetSupportedImages(BaseItem item);

        protected async Task<IEnumerable<RemoteImageInfo>> FilterEmptyImages(IEnumerable<RemoteImageInfo> images)
        {
            using var httpClient = _httpClientFactory.CreateClient(Constants.HttpClientImageProbe);
            var sanitizer = new RemoteImageUrlSanitizer(httpClient);
            var res = await Task.WhenAll(images.Select(async i => {
                var sanitizedUrl = await sanitizer.SanitizeRemoteImageUrl(i.Url);
                if (string.IsNullOrEmpty(sanitizedUrl))
                    return null;

                i.Url = sanitizedUrl;
                return i;
            }));

            return res.Where(i => i != null).ToArray();
        }

        protected async Task FillImageDimensions(IEnumerable<RemoteImageInfo> images, CancellationToken cancellationToken)
        {
            var list = images?.Where(i => i != null && !string.IsNullOrWhiteSpace(i.Url)).ToArray()
                ?? Array.Empty<RemoteImageInfo>();
            if (list.Length == 0)
                return;

            using var limiter = new SemaphoreSlim(6);
            using var httpClient = _httpClientFactory.CreateClient(Constants.HttpClientMetadata);
            await Task.WhenAll(list.Select(async image =>
            {
                await limiter.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await TryFillImageDimensions(httpClient, image, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    limiter.Release();
                }
            })).ConfigureAwait(false);
        }

        private static async Task TryFillImageDimensions(HttpClient httpClient, RemoteImageInfo image, CancellationToken cancellationToken)
        {
            if (image.Width.GetValueOrDefault() > 0 && image.Height.GetValueOrDefault() > 0)
                return;

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, image.Url);
                request.Headers.Range = new RangeHeaderValue(0, 65535);
                using var response = await httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                    return;

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                var buffer = new byte[65536];
                var read = 0;
                while (read < buffer.Length)
                {
                    var n = await stream.ReadAsync(buffer.AsMemory(read, buffer.Length - read), cancellationToken).ConfigureAwait(false);
                    if (n <= 0)
                        break;
                    read += n;
                }

                if (ImageDimensionReader.TryRead(buffer.AsSpan(0, read), out var width, out var height))
                {
                    image.Width = width;
                    image.Height = height;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Keep the image even if dimensions cannot be read.
            }
        }
    }
}
