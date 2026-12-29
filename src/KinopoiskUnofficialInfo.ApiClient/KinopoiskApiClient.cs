using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace KinopoiskUnofficialInfo.ApiClient
{
    public class KinopoiskApiClient : IKinopoiskApiClient
    {
        private readonly ILogger<KinopoiskApiClient> _logger;
        private readonly IKinopoiskHttpClientFactory _httpClientFactory;

        public KinopoiskApiClient(ILogger<KinopoiskApiClient> logger, IKinopoiskHttpClientFactory httpClientFactory)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        }

        private async Task<T> Invoke<T>(Func<Client, CancellationToken, Task<T>> method, CancellationToken? ct, [CallerMemberName] string memberName = "")
        {
            var token = ct ?? CancellationToken.None;
            Exception last = null;
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    _logger.LogDebug("{Member} request starting, attempt {Attempt}...", memberName, attempt);
                    using var httpClient = _httpClientFactory.CreateKinopoiskApiClient();
                    var apiClient = new Client(httpClient);
                    var res = await method.Invoke(apiClient, token);
                    _logger.LogDebug("{Member} request complete successfully", memberName);
                    return res;
                }
                catch (ApiException e) when (IsTransient(e.StatusCode) && attempt < 3)
                {
                    last = e;
                    _logger.LogWarning("Kinopoisk API HTTP {StatusCode} on {Member}, retry {Attempt}/3", e.StatusCode, memberName, attempt);
                    await Task.Delay(500 * (1 << (attempt - 1)), token).ConfigureAwait(false);
                }
                catch (ApiException e)
                {
                    _logger.LogError("Received non-success result status code {StatusCode} from Kinopoisk API", e.StatusCode);
                    throw;
                }
            }

            _logger.LogError("Received non-success result status code from Kinopoisk API after retries");
            throw last ?? new InvalidOperationException("Kinopoisk API request failed.");
        }

        private static bool IsTransient(int statusCode)
            => statusCode == 402 || statusCode == 403 || statusCode == 429 || statusCode == 502 || statusCode == 503;

        public Task<Film> GetSingleFilm(int filmId, CancellationToken? cancellationToken = null)
            => Invoke((client, ct) => client.FilmsAsync(filmId, ct), cancellationToken);

        public Task<ICollection<StaffResponse>> GetStaff(int filmId, CancellationToken? cancellationToken = null)
            => Invoke((client, ct) => client.StaffAllAsync(filmId, ct), cancellationToken);

        public Task<FilmSearchResponse> SearchByKeyword(string keyword, int page = 1, CancellationToken? cancellationToken = null)
            => Invoke((client, ct) => client.SearchByKeywordAsync(keyword, null, ct), cancellationToken);

        public Task<PersonResponse> GetPerson(int personId, CancellationToken? cancellationToken = null)
            => Invoke((client, ct) => client.StaffAsync(personId, ct), cancellationToken);

        public Task<VideoResponse> GetTrailers(int filmId, CancellationToken? cancellationToken = null)
        {
            return Invoke(async (client, ct) => {
                try {
                    return await client.VideosAsync(filmId, ct);
                } catch (ApiException e)
                {
                    if (e.StatusCode == 404)
                        return new VideoResponse();
                    throw;
                }
            }, cancellationToken);
        }

        public Task<FilmFrameResponse> GetFrames(int filmId, CancellationToken? cancellationToken = null)
        {
            return Invoke(async (client, ct) => {
                try {
                    return await client.FramesAsync(filmId, ct);
                } catch (ApiException e)
                {
                    if (e.StatusCode == 404)
                        return new FilmFrameResponse();
                    throw;
                }
            }, cancellationToken);
        }

        public Task<DistributionResponse> GetDistributions(int filmId, CancellationToken? cancellationToken = null)
        {
            return Invoke(async (client, ct) => {
                try {
                    return await client.DistributionsAsync(filmId, ct);
                } catch (ApiException e)
                {
                    if (e.StatusCode == 404)
                        return new DistributionResponse();
                    throw;
                }
            }, cancellationToken);
        }

        public Task<SeasonResponse> GetSeasons(int filmId, CancellationToken? cancellationToken = null)
        {
            return Invoke(async (client, ct) => {
                try {
                    return await client.SeasonsAsync(filmId, ct);
                } catch (ApiException e)
                {
                    if (e.StatusCode == 404)
                        return new SeasonResponse();
                    throw;
                }
            }, cancellationToken);
        }

        public async Task<FilmImagesResponse> GetImages(int filmId, string imageType, int page = 1, CancellationToken? cancellationToken = null)
        {
            var ct = cancellationToken ?? CancellationToken.None;
            Exception last = null;
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    _logger.LogDebug("GetImages request starting, attempt {Attempt}...", attempt);
                    using var httpClient = _httpClientFactory.CreateKinopoiskApiClient();
                    var url = $"https://kinopoiskapiunofficial.tech/api/v2.2/films/{filmId}/images?type={Uri.EscapeDataString(imageType ?? "STILL")}&page={page}";
                    using var response = await httpClient.GetAsync(url, ct).ConfigureAwait(false);
                    if ((int)response.StatusCode == 404)
                        return new FilmImagesResponse();

                    var body = await ReadLimitedString(response.Content, 8 * 1024 * 1024, ct).ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        if (IsTransient((int)response.StatusCode) && attempt < 3)
                        {
                            _logger.LogWarning("Kinopoisk API HTTP {Status} on GetImages, retry {Attempt}/3", (int)response.StatusCode, attempt);
                            await Task.Delay(500 * (1 << (attempt - 1)), ct).ConfigureAwait(false);
                            continue;
                        }

                        _logger.LogError("Received non-success result status code {Status} from Kinopoisk API", (int)response.StatusCode);
                        throw new ApiException("GetImages failed", (int)response.StatusCode, body, null, null);
                    }

                    _logger.LogDebug("GetImages request complete successfully");
                    return JsonConvert.DeserializeObject<FilmImagesResponse>(body) ?? new FilmImagesResponse();
                }
                catch (ApiException)
                {
                    throw;
                }
                catch (Exception e) when (attempt < 3)
                {
                    last = e;
                    _logger.LogWarning(e, "GetImages request failed for film {FilmId} type {ImageType}, retry {Attempt}/3", filmId, imageType, attempt);
                    await Task.Delay(500 * (1 << (attempt - 1)), ct).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    _logger.LogError(e, "GetImages request failed for film {FilmId} type {ImageType}", filmId, imageType);
                    throw;
                }
            }

            throw last ?? new InvalidOperationException("GetImages failed.");
        }

        private static async Task<string> ReadLimitedString(HttpContent content, int maxBytes, CancellationToken cancellationToken)
        {
            await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            var total = 0;
            while (true)
            {
                var read = await stream.ReadAsync(chunk.AsMemory(0, chunk.Length), cancellationToken).ConfigureAwait(false);
                if (read <= 0)
                    break;

                total += read;
                if (total > maxBytes)
                    throw new InvalidOperationException("Kinopoisk API response exceeds size limit.");

                buffer.Write(chunk, 0, read);
            }

            return Encoding.UTF8.GetString(buffer.ToArray());
        }
    }
}