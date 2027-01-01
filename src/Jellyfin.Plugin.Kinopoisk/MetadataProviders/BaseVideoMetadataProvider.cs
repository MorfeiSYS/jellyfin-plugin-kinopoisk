using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Kinopoisk.ProviderIdResolvers;
using KinopoiskUnofficialInfo.ApiClient;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Kinopoisk.MetadataProviders
{
    public abstract class BaseVideoMetadataProvider<TItemType, TLookupInfoType> : BaseMetadataProvider, IRemoteMetadataProvider<TItemType, TLookupInfoType>
        where TItemType : BaseItem, IHasLookupInfo<TLookupInfoType>
        where TLookupInfoType : ItemLookupInfo, new()
    {
        private readonly ILogger _logger;
        private readonly IKinopoiskApiClient _apiClient;
        private readonly IProviderIdResolver<TLookupInfoType> _providerIdResolver;

        public BaseVideoMetadataProvider(IKinopoiskApiClient kinopoiskApiClient, IProviderIdResolver<TLookupInfoType> providerIdResolver, ILogger logger, IHttpClientFactory httpClientFactory)
            : base(httpClientFactory)
        {
            _logger = logger ?? throw new System.ArgumentNullException(nameof(logger));
            _apiClient = kinopoiskApiClient ?? throw new System.ArgumentNullException(nameof(kinopoiskApiClient));
            _providerIdResolver = providerIdResolver ?? throw new System.ArgumentNullException(nameof(providerIdResolver));
        }

        protected abstract TItemType ConvertResponseToItem(Film apiResponse);

        public async Task<MetadataResult<TItemType>> GetMetadata(TLookupInfoType info, CancellationToken cancellationToken)
        {
            var result = new MetadataResult<TItemType>()
            {
                QueriedById = true,
                Provider = Constants.ProviderName,
                ResultLanguage = Constants.ProviderMetadataLanguage
            };

            var (resolveResult, kinopoiskId) = await _providerIdResolver.TryResolve(info, cancellationToken);
            if (!resolveResult)
                return result;

            var film = await _apiClient.GetSingleFilm(kinopoiskId, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            result.Item = ConvertResponseToItem(film);
            if (result.Item != null)
                result.HasMetadata = true;

            try
            {
                var staff = await _apiClient.GetStaff(kinopoiskId, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                var sanitizedPersons = await SanitizeEmptyImagePersonInfos((staff ?? System.Array.Empty<StaffResponse>()).ToPersonInfos(), cancellationToken);
                foreach (var item in sanitizedPersons)
                    result.AddPerson(item);
            }
            catch (System.OperationCanceledException)
            {
                throw;
            }
            catch (System.Exception ex)
            {
                _logger.LogDebug(ex, "Kinopoisk staff request failed for {Id}", kinopoiskId);
            }

            try
            {
                var trailers = await _apiClient.GetTrailers(kinopoiskId, cancellationToken);
                var remoteTrailers = trailers.ToMediaUrls();
                if (remoteTrailers is not null && result.Item != null)
                    result.Item.RemoteTrailers = remoteTrailers;
            }
            catch (System.OperationCanceledException)
            {
                throw;
            }
            catch (System.Exception ex)
            {
                _logger.LogDebug(ex, "Kinopoisk trailers request failed for {Id}", kinopoiskId);
            }

            try
            {
                if (result.Item != null)
                {
                    var distributions = await _apiClient.GetDistributions(kinopoiskId, cancellationToken);
                    result.Item.ApplyDistributions(distributions);
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogDebug(ex, "Kinopoisk distributions request failed for {Id}", kinopoiskId);
            }

            return result;
        }

        public async Task<IEnumerable<RemoteSearchResult>> GetSearchResults(TLookupInfoType searchInfo, CancellationToken cancellationToken)
        {
            if (searchInfo.TryGetProviderId(Constants.ProviderId, out var kinopoiskIdStr)
                && int.TryParse(kinopoiskIdStr, out var kinopoiskId))
            {
                var singleResult = (await _apiClient.GetSingleFilm(kinopoiskId, cancellationToken)).ToRemoteSearchResult();
                return Enumerable.Repeat(singleResult, 1);
            }
            else
            {
                try
                {
                    return (await _apiClient.SearchByKeyword(searchInfo.Name, cancellationToken: cancellationToken)).ToRemoteSearchResults(_logger);
                }
                catch (System.OperationCanceledException)
                {
                    throw;
                }
                catch (System.Exception ex)
                {
                    _logger.LogWarning(ex, "Kinopoisk search failed for '{Name}'", searchInfo.Name);
                    return Enumerable.Empty<RemoteSearchResult>();
                }
            }
        }

        protected async Task<IEnumerable<PersonInfo>> SanitizeEmptyImagePersonInfos(IEnumerable<PersonInfo> images, CancellationToken cancellationToken)
        {
            using var httpClient = _httpClientFactory.CreateClient(Constants.HttpClientImageProbe);
            var sanitizer = new RemoteImageUrlSanitizer(httpClient);
            var res = await Task.WhenAll(images.Select(async p => {
                await RemoteRequestGate.ImageProbes.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    var sanitized = await sanitizer.SanitizeRemoteImageUrl(p.ImageUrl, cancellationToken);
                    p.ImageUrl = sanitized ?? (RemoteUrlGuard.IsAllowedImageUrl(p.ImageUrl) ? p.ImageUrl : null);
                    return p;
                }
                finally
                {
                    RemoteRequestGate.ImageProbes.Release();
                }
            }));

            return res.Where(i => i != null).ToArray();
        }
    }
}
