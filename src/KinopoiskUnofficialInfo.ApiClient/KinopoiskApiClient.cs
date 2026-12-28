using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Runtime.CompilerServices;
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
            try
            {
                _logger.LogDebug($"{memberName} request starting...");
                using var httpClient = _httpClientFactory.CreateKinopoiskApiClient();
                var apiClient = new Client(httpClient);
                var res = await method.Invoke(apiClient, ct ?? CancellationToken.None);
                _logger.LogDebug($"{memberName} request complete successfully");
                return res;
            }
            catch (ApiException e)
            {
                _logger.LogError($"Received non-success result status code {e.StatusCode} from Kinopoisk API, response content is:\n{e.Response}");
                throw;
            }
        }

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
            try
            {
                _logger.LogDebug("GetImages request starting...");
                using var httpClient = _httpClientFactory.CreateKinopoiskApiClient();
                var url = $"https://kinopoiskapiunofficial.tech/api/v2.2/films/{filmId}/images?type={Uri.EscapeDataString(imageType ?? "STILL")}&page={page}";
                using var response = await httpClient.GetAsync(url, ct).ConfigureAwait(false);
                if ((int)response.StatusCode == 404)
                    return new FilmImagesResponse();

                var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Received non-success result status code {Status} from Kinopoisk API, response content is:\n{Body}", (int)response.StatusCode, body);
                    throw new ApiException("GetImages failed", (int)response.StatusCode, body, null, null);
                }

                _logger.LogDebug("GetImages request complete successfully");
                return JsonConvert.DeserializeObject<FilmImagesResponse>(body) ?? new FilmImagesResponse();
            }
            catch (ApiException)
            {
                throw;
            }
            catch (Exception e)
            {
                _logger.LogError(e, "GetImages request failed for film {FilmId} type {ImageType}", filmId, imageType);
                throw;
            }
        }
    }
}