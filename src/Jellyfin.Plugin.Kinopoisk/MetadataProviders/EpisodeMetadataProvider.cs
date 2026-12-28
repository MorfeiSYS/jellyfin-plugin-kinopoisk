using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Kinopoisk.ProviderIdResolvers;
using KinopoiskUnofficialInfo.ApiClient;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Providers;
using Microsoft.Extensions.Logging;
using JellyfinEpisode = MediaBrowser.Controller.Entities.TV.Episode;

namespace Jellyfin.Plugin.Kinopoisk.MetadataProviders
{
    public class EpisodeMetadataProvider : BaseMetadataProvider, IRemoteMetadataProvider<JellyfinEpisode, EpisodeInfo>
    {
        private readonly IKinopoiskApiClient _apiClient;
        private readonly IProviderIdResolver<EpisodeInfo> _resolver;
        private readonly ILogger<EpisodeMetadataProvider> _logger;

        public EpisodeMetadataProvider(
            IKinopoiskApiClient apiClient,
            IProviderIdResolver<EpisodeInfo> resolver,
            ILogger<EpisodeMetadataProvider> logger,
            IHttpClientFactory httpClientFactory)
            : base(httpClientFactory)
        {
            _apiClient = apiClient ?? throw new System.ArgumentNullException(nameof(apiClient));
            _resolver = resolver ?? throw new System.ArgumentNullException(nameof(resolver));
            _logger = logger ?? throw new System.ArgumentNullException(nameof(logger));
        }

        public async Task<MetadataResult<JellyfinEpisode>> GetMetadata(EpisodeInfo info, CancellationToken cancellationToken)
        {
            var result = new MetadataResult<JellyfinEpisode>
            {
                Provider = Constants.ProviderName,
                ResultLanguage = Constants.ProviderMetadataLanguage
            };

            if (info?.IndexNumber is null || info.ParentIndexNumber is null)
                return result;

            var (ok, seriesId) = await _resolver.TryResolve(info, cancellationToken);
            if (!ok)
                return result;

            SeasonResponse seasons;
            try
            {
                seasons = await _apiClient.GetSeasons(seriesId, cancellationToken);
            }
            catch (System.Exception ex)
            {
                _logger.LogDebug(ex, "Kinopoisk seasons request failed for {Id}", seriesId);
                return result;
            }

            var episode = seasons?.Items?
                .SelectMany(s => s.Episodes ?? Enumerable.Empty<KinopoiskUnofficialInfo.ApiClient.Episode>())
                .FirstOrDefault(e => e.SeasonNumber == info.ParentIndexNumber && e.EpisodeNumber == info.IndexNumber);

            if (episode is null)
                return result;

            int? runtime = null;
            try
            {
                var film = await _apiClient.GetSingleFilm(seriesId, cancellationToken);
                if (film?.FilmLength > 0)
                    runtime = film.FilmLength;
            }
            catch (System.Exception ex)
            {
                _logger.LogDebug(ex, "Kinopoisk series details request failed for {Id}", seriesId);
            }

            result.Item = episode.ToEpisode(runtime);
            result.HasMetadata = result.Item != null;
            result.QueriedById = true;
            return result;
        }

        public Task<IEnumerable<RemoteSearchResult>> GetSearchResults(EpisodeInfo searchInfo, CancellationToken cancellationToken)
            => Task.FromResult(Enumerable.Empty<RemoteSearchResult>());
    }
}
