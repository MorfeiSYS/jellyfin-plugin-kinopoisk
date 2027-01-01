using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        private static readonly SemaphoreSlim ApiGate = new(3);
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
                    await ApiGate.WaitAsync(token).ConfigureAwait(false);
                    try
                    {
                        _logger.LogDebug("{Member} request starting, attempt {Attempt}...", memberName, attempt);
                        using var httpClient = _httpClientFactory.CreateKinopoiskApiClient();
                        var apiClient = new Client(httpClient);
                        var res = await method.Invoke(apiClient, token);
                        _logger.LogDebug("{Member} request complete successfully", memberName);
                        return res;
                    }
                    finally
                    {
                        ApiGate.Release();
                    }
                }
                catch (ApiException e) when (IsTransient(e.StatusCode, e.Response) && attempt < 3)
                {
                    last = e;
                    _logger.LogWarning("Kinopoisk API HTTP {StatusCode} on {Member}, retry {Attempt}/3", e.StatusCode, memberName, attempt);
                    await Task.Delay(500 * (1 << (attempt - 1)), token).ConfigureAwait(false);
                }
                catch (ApiException e)
                {
                    if (e.StatusCode == 200)
                        _logger.LogError(e, "Kinopoisk API returned HTTP 200 on {Member}, but the response could not be parsed", memberName);
                    else if (e.StatusCode == 404)
                        _logger.LogDebug("Kinopoisk API HTTP 404 on {Member}", memberName);
                    else
                        _logger.LogError("Received non-success result status code {StatusCode} from Kinopoisk API", e.StatusCode);
                    throw;
                }
                catch (Exception e) when (attempt < 3 && IsRetryableNetworkError(e, token))
                {
                    last = e;
                    LogRetry(e, "Kinopoisk API request failed on {Member}, retry {Attempt}/3", memberName, attempt);
                    await Task.Delay(500 * (1 << (attempt - 1)), token).ConfigureAwait(false);
                }
            }

            _logger.LogError("Received non-success result status code from Kinopoisk API after retries");
            throw last ?? new InvalidOperationException("Kinopoisk API request failed.");
        }

        private static bool IsTransient(int statusCode, string body = null)
        {
            if (statusCode == 402 || statusCode == 403 || statusCode == 429
                || statusCode == 500 || statusCode == 502 || statusCode == 503 || statusCode == 504)
                return true;

            // Kinopoisk API (Spring) returns 400 when its upstream call fails with status -1.
            return statusCode == 400
                && !string.IsNullOrEmpty(body)
                && (body.IndexOf("three-digit positive integer", StringComparison.OrdinalIgnoreCase) >= 0
                    || body.IndexOf("Status code '-1'", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool IsRetryableNetworkError(Exception e, CancellationToken token)
        {
            if (token.IsCancellationRequested)
                return false;
            return e is HttpRequestException
                || e is TimeoutException
                || e is OperationCanceledException;
        }

        private void LogRetry(Exception e, string message, params object[] args)
        {
            if (e is TimeoutException || e is OperationCanceledException)
            {
                var values = new object[(args?.Length ?? 0) + 1];
                if (args != null && args.Length > 0)
                    Array.Copy(args, values, args.Length);
                values[values.Length - 1] = e.Message;
                _logger.LogWarning(message + ": {Reason}", values);
                return;
            }

            _logger.LogWarning(e, message, args);
        }

        public Task<Film> GetSingleFilm(int filmId, CancellationToken? cancellationToken = null)
            => Invoke((client, ct) => client.FilmsAsync(filmId, ct), cancellationToken);

        public Task<ICollection<StaffResponse>> GetStaff(int filmId, CancellationToken? cancellationToken = null)
        {
            return Invoke(async (client, ct) => {
                try {
                    return await client.StaffAllAsync(filmId, ct);
                } catch (ApiException e)
                {
                    if (e.StatusCode == 404)
                    {
                        _logger.LogDebug("Kinopoisk staff not found for film {FilmId}", filmId);
                        return (ICollection<StaffResponse>)new List<StaffResponse>();
                    }
                    throw;
                }
            }, cancellationToken);
        }

        public async Task<FilmSearchResponse> SearchByKeyword(string keyword, int page = 1, CancellationToken? cancellationToken = null)
        {
            var ct = cancellationToken ?? CancellationToken.None;
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return new FilmSearchResponse
                {
                    Keyword = keyword ?? string.Empty,
                    Films = new List<FilmSearchResponse_films>()
                };
            }

            if (page < 1)
                page = 1;

            Exception last = null;
            try
            {
                var url = "https://kinopoiskapiunofficial.tech/api/v2.1/films/search-by-keyword?keyword="
                    + Uri.EscapeDataString(keyword) + "&page=" + page;
                var (status, body) = await GetApi(url, ct).ConfigureAwait(false);
                if (status == 200)
                {
                    var parsed = JsonConvert.DeserializeObject<FilmSearchResponse>(body, JsonTransformator.TransformSettings(new JsonSerializerSettings()));
                    if (parsed != null)
                    {
                        parsed.Keyword ??= keyword;
                        parsed.Films ??= new List<FilmSearchResponse_films>();
                        return parsed;
                    }
                }

                last = new ApiException("SearchByKeyword failed", status, body, null, null);
                _logger.LogWarning("Kinopoisk search-by-keyword HTTP {Status} for '{Keyword}', trying /api/v2.2/films", status, keyword);
            }
            catch (Exception e) when (IsRetryableNetworkError(e, ct) || e is not OperationCanceledException)
            {
                last = e;
                _logger.LogWarning(e, "Kinopoisk search-by-keyword failed for '{Keyword}', trying /api/v2.2/films", keyword);
            }

            try
            {
                var fallback = await SearchByFilters(keyword, page, ct).ConfigureAwait(false);
                if (fallback != null)
                    return fallback;
            }
            catch (Exception e) when (IsRetryableNetworkError(e, ct) || e is not OperationCanceledException)
            {
                last = e;
                _logger.LogError(e, "Kinopoisk fallback search failed for '{Keyword}'", keyword);
            }

            throw last ?? new InvalidOperationException("Kinopoisk search failed.");
        }

        private async Task<FilmSearchResponse> SearchByFilters(string keyword, int page, CancellationToken ct)
        {
            var url = "https://kinopoiskapiunofficial.tech/api/v2.2/films?keyword="
                + Uri.EscapeDataString(keyword) + "&page=" + page;
            var (status, body) = await GetApi(url, ct).ConfigureAwait(false);
            if (status != 200)
                throw new ApiException("SearchByFilters failed", status, body, null, null);

            var parsed = JsonConvert.DeserializeObject<FilmListV22Response>(body) ?? new FilmListV22Response();
            var films = (parsed.Items ?? new List<FilmListV22Item>())
                .Where(i => i != null && i.KinopoiskId > 0)
                .Select(ToSearchFilm)
                .ToList();

            return new FilmSearchResponse
            {
                Keyword = keyword,
                PagesCount = parsed.TotalPages,
                SearchFilmsCountResult = parsed.Total > 0 ? parsed.Total : films.Count,
                Films = films
            };
        }

        private static FilmSearchResponse_films ToSearchFilm(FilmListV22Item item)
        {
            var type = FilmSearchResponse_filmsType.UNKNOWN;
            if (string.Equals(item.Type, "FILM", StringComparison.OrdinalIgnoreCase))
                type = FilmSearchResponse_filmsType.FILM;
            else if (string.Equals(item.Type, "TV_SHOW", StringComparison.OrdinalIgnoreCase)
                || string.Equals(item.Type, "TV_SERIES", StringComparison.OrdinalIgnoreCase)
                || string.Equals(item.Type, "MINI_SERIES", StringComparison.OrdinalIgnoreCase))
                type = FilmSearchResponse_filmsType.TV_SHOW;

            return new FilmSearchResponse_films
            {
                FilmId = item.KinopoiskId,
                NameRu = item.NameRu,
                NameEn = string.IsNullOrWhiteSpace(item.NameEn) ? item.NameOriginal : item.NameEn,
                Type = type,
                Year = item.Year.HasValue ? item.Year.Value.ToString() : null,
                Rating = item.RatingKinopoisk.HasValue ? item.RatingKinopoisk.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
                PosterUrl = item.PosterUrl,
                PosterUrlPreview = item.PosterUrlPreview
            };
        }

        private async Task<(int Status, string Body)> GetApi(string url, CancellationToken ct)
        {
            Exception last = null;
            var lastStatus = 0;
            var lastBody = string.Empty;
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    await ApiGate.WaitAsync(ct).ConfigureAwait(false);
                    int status;
                    string body;
                    bool success;
                    try
                    {
                        using var httpClient = _httpClientFactory.CreateKinopoiskApiClient();
                        using var response = await httpClient.GetAsync(url, ct).ConfigureAwait(false);
                        body = await ReadLimitedString(response.Content, 8 * 1024 * 1024, ct).ConfigureAwait(false);
                        status = (int)response.StatusCode;
                        success = response.IsSuccessStatusCode;
                    }
                    finally
                    {
                        ApiGate.Release();
                    }
                    if (success)
                        return (status, body);

                    lastStatus = status;
                    lastBody = body;
                    last = new ApiException("Kinopoisk API request failed", status, body, null, null);
                    if (IsTransient(status, body) && attempt < 3)
                    {
                        _logger.LogWarning("Kinopoisk API HTTP {Status} on GET, retry {Attempt}/3", status, attempt);
                        await Task.Delay(500 * (1 << (attempt - 1)), ct).ConfigureAwait(false);
                        continue;
                    }

                    return (status, body);
                }
                catch (Exception e) when (attempt < 3 && IsRetryableNetworkError(e, ct))
                {
                    last = e;
                    LogRetry(e, "Kinopoisk API GET failed, retry {Attempt}/3", attempt);
                    await Task.Delay(500 * (1 << (attempt - 1)), ct).ConfigureAwait(false);
                }
            }

            if (lastStatus > 0)
                return (lastStatus, lastBody);

            throw last ?? new InvalidOperationException("Kinopoisk API request failed.");
        }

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
                    if (e.StatusCode == 404 || e.StatusCode == 200)
                    {
                        _logger.LogWarning(e, "Kinopoisk distributions unavailable for film {FilmId}", filmId);
                        return new DistributionResponse();
                    }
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
                    await ApiGate.WaitAsync(ct).ConfigureAwait(false);
                    int status;
                    string body;
                    try
                    {
                        _logger.LogDebug("GetImages request starting, attempt {Attempt}...", attempt);
                        using var httpClient = _httpClientFactory.CreateKinopoiskApiClient();
                        var url = $"https://kinopoiskapiunofficial.tech/api/v2.2/films/{filmId}/images?type={Uri.EscapeDataString(imageType ?? "STILL")}&page={page}";
                        using var response = await httpClient.GetAsync(url, ct).ConfigureAwait(false);
                        status = (int)response.StatusCode;
                        if (status == 404)
                            return new FilmImagesResponse();

                        body = await ReadLimitedString(response.Content, 8 * 1024 * 1024, ct).ConfigureAwait(false);
                    }
                    finally
                    {
                        ApiGate.Release();
                    }

                    if (status < 200 || status >= 300)
                    {
                        if (IsTransient(status, body) && attempt < 3)
                        {
                            _logger.LogWarning("Kinopoisk API HTTP {Status} on GetImages, retry {Attempt}/3", status, attempt);
                            await Task.Delay(500 * (1 << (attempt - 1)), ct).ConfigureAwait(false);
                            continue;
                        }

                        _logger.LogError("Received non-success result status code {Status} from Kinopoisk API", status);
                        throw new ApiException("GetImages failed", status, body, null, null);
                    }

                    _logger.LogDebug("GetImages request complete successfully");
                    return JsonConvert.DeserializeObject<FilmImagesResponse>(body) ?? new FilmImagesResponse();
                }
                catch (ApiException)
                {
                    throw;
                }
                catch (Exception e) when (attempt < 3 && (IsRetryableNetworkError(e, ct) || e is not OperationCanceledException))
                {
                    last = e;
                    LogRetry(e, "GetImages request failed for film {FilmId} type {ImageType}, retry {Attempt}/3", filmId, imageType, attempt);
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

        private sealed class FilmListV22Response
        {
            [JsonProperty("total")]
            public int Total { get; set; }

            [JsonProperty("totalPages")]
            public int TotalPages { get; set; }

            [JsonProperty("items")]
            public List<FilmListV22Item> Items { get; set; }
        }

        private sealed class FilmListV22Item
        {
            [JsonProperty("kinopoiskId")]
            public int KinopoiskId { get; set; }

            [JsonProperty("nameRu")]
            public string NameRu { get; set; }

            [JsonProperty("nameEn")]
            public string NameEn { get; set; }

            [JsonProperty("nameOriginal")]
            public string NameOriginal { get; set; }

            [JsonProperty("type")]
            public string Type { get; set; }

            [JsonProperty("year")]
            public int? Year { get; set; }

            [JsonProperty("ratingKinopoisk")]
            public double? RatingKinopoisk { get; set; }

            [JsonProperty("posterUrl")]
            public string PosterUrl { get; set; }

            [JsonProperty("posterUrlPreview")]
            public string PosterUrlPreview { get; set; }
        }
    }
}