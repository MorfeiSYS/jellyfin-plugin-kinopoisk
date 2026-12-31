using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Kinopoisk.ProviderIdResolvers;
using KinopoiskUnofficialInfo.ApiClient;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Kinopoisk.MetadataProviders
{
    public class VideoImageProvider : BaseImageProvider
    {
        private const int MaxImagePages = 3;
        private readonly ILogger<VideoImageProvider> _logger;
        private readonly IKinopoiskApiClient _apiClient;
        private readonly IProviderIdResolver<BaseItem> _providerIdResolver;
        private readonly ExtraImageSources _extraImageSources;

        public override string Name => Constants.ProviderName;

        public VideoImageProvider(IKinopoiskApiClient kinopoiskApiClient, IProviderIdResolver<BaseItem> providerIdResolver, ExtraImageSources extraImageSources, ILogger<VideoImageProvider> logger, IHttpClientFactory httpClientFactory)
            : base(httpClientFactory)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _apiClient = kinopoiskApiClient ?? throw new ArgumentNullException(nameof(kinopoiskApiClient));
            _providerIdResolver = providerIdResolver ?? throw new ArgumentNullException(nameof(providerIdResolver));
            _extraImageSources = extraImageSources ?? throw new ArgumentNullException(nameof(extraImageSources));
        }

        public override bool Supports(BaseItem item)
            => item is Movie || item is Series;

        public override IEnumerable<ImageType> GetSupportedImages(BaseItem item)
            => KinopoiskImageSelection.GetEnabledTypes();

        public override async Task<IEnumerable<RemoteImageInfo>> GetImages(BaseItem item, CancellationToken cancellationToken)
        {
            var (resolveResult, kinopoiskId) = await _providerIdResolver.TryResolve(item, cancellationToken);

            var enabled = KinopoiskImageSelection.GetEnabledTypes();
            if (enabled.Count == 0)
                return Enumerable.Empty<RemoteImageInfo>();

            var needPrimary = KinopoiskImageSelection.IsEnabled(ImageType.Primary);
            var needBackdrop = KinopoiskImageSelection.IsEnabled(ImageType.Backdrop);
            var needThumb = KinopoiskImageSelection.IsEnabled(ImageType.Thumb);
            var needBanner = KinopoiskImageSelection.IsEnabled(ImageType.Banner);

            Film film = null;
            FilmFrameResponse frames = null;
            FilmImagesResponse posters = null;
            FilmImagesResponse stills = null;
            FilmImagesResponse wallpapers = null;
            FilmImagesResponse fanArt = null;
            FilmImagesResponse covers = null;

            if (resolveResult)
            {
                try
                {
                    film = await _apiClient.GetSingleFilm(kinopoiskId, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Kinopoisk film request failed for {Id}", kinopoiskId);
                }

                if (needBackdrop || needThumb)
                    frames = await SafeGet(() => _apiClient.GetFrames(kinopoiskId, cancellationToken), "frames", kinopoiskId);

                posters = needPrimary
                    ? await GetAllImages(kinopoiskId, "POSTER", cancellationToken)
                    : null;
                stills = needBackdrop
                    ? await GetAllImages(kinopoiskId, "STILL", cancellationToken)
                    : null;
                wallpapers = needBackdrop
                    ? await GetAllImages(kinopoiskId, "WALLPAPER", cancellationToken)
                    : null;
                fanArt = needBackdrop
                    ? await GetAllImages(kinopoiskId, "FAN_ART", cancellationToken)
                    : null;
                covers = needBanner
                    ? await GetAllImages(kinopoiskId, "COVER", cancellationToken)
                    : null;
            }

            var preferredLanguage = PosterLanguage.FromItem(item);
            var kinopoiskPosterLanguage = PosterLanguage.KinopoiskPosterLanguage(film, preferredLanguage);
            var images = film.ToRemoteImageInfos(frames, posters, stills, wallpapers, covers, fanArt, kinopoiskPosterLanguage)
                .Where(i => KinopoiskImageSelection.IsEnabled(i.Type))
                .ToList();

            if (needPrimary && kinopoiskId > 0
                && !images.Any(i => i.Type == ImageType.Primary))
            {
                var fallback = $"https://kinopoiskapiunofficial.tech/images/posters/kp/{kinopoiskId}.jpg";
                if (RemoteUrlGuard.TryNormalizeImageUrl(fallback, out var fallbackUrl))
                {
                    images.Insert(0, new RemoteImageInfo
                    {
                        Type = ImageType.Primary,
                        Url = fallbackUrl,
                        Language = kinopoiskPosterLanguage,
                        ProviderName = Constants.ProviderName
                    });
                }
            }

            var postersOnly = images.Where(i => i.Type == ImageType.Primary);
            var others = images.Where(i => i.Type != ImageType.Primary).ToList();
            var filteredPosters = (await FilterEmptyImages(postersOnly, cancellationToken)).ToList();
            var hasLocalizedKinopoiskPoster = PosterPriority.HasLocalizedKinopoiskPoster(filteredPosters, preferredLanguage);

            var extra = await _extraImageSources.GetImages(
                    item,
                    film?.ImdbId ?? item.GetProviderId(MetadataProvider.Imdb),
                    includeTmdbPosters: needPrimary && !hasLocalizedKinopoiskPoster,
                    preferredLanguage,
                    cancellationToken)
                .ConfigureAwait(false);
            foreach (var image in extra)
            {
                if (!KinopoiskImageSelection.IsEnabled(image.Type))
                    continue;
                if (filteredPosters.Concat(others).Any(i => i.Type == image.Type && string.Equals(i.Url, image.Url, StringComparison.OrdinalIgnoreCase)))
                    continue;
                if (image.Type == ImageType.Primary)
                    filteredPosters.Add(image);
                else
                    others.Add(image);
            }

            var extraPosters = filteredPosters.Where(i => !string.Equals(i.ProviderName, Constants.ProviderName, StringComparison.OrdinalIgnoreCase));
            var checkedExtraPosters = await FilterEmptyImages(extraPosters, cancellationToken);
            var kinopoiskPosters = filteredPosters.Where(i => string.Equals(i.ProviderName, Constants.ProviderName, StringComparison.OrdinalIgnoreCase));
            var result = PosterPriority.Order(
                kinopoiskPosters.Concat(checkedExtraPosters).Concat(others),
                preferredLanguage,
                hasLocalizedKinopoiskPoster).ToList();
            await FillImageDimensions(result, cancellationToken);
            return result;
        }

        private async Task<FilmImagesResponse> GetAllImages(int kinopoiskId, string imageType, CancellationToken cancellationToken)
        {
            var merged = new FilmImagesResponse { Items = new List<FilmImageItem>() };
            var first = await SafeGet(() => _apiClient.GetImages(kinopoiskId, imageType, 1, cancellationToken), imageType, kinopoiskId);
            AppendImages(merged, first);

            var totalPages = first?.TotalPages ?? 1;
            if (totalPages < 1)
                totalPages = 1;
            var lastPage = Math.Min(totalPages, MaxImagePages);
            for (var page = 2; page <= lastPage; page++)
            {
                var next = await SafeGet(() => _apiClient.GetImages(kinopoiskId, imageType, page, cancellationToken), imageType, kinopoiskId);
                AppendImages(merged, next);
            }

            merged.Total = merged.Items.Count;
            merged.TotalPages = lastPage;
            return merged;
        }

        private static void AppendImages(FilmImagesResponse target, FilmImagesResponse source)
        {
            if (source?.Items is null)
                return;

            foreach (var item in source.Items)
            {
                if (item != null)
                    target.Items.Add(item);
            }
        }

        private async Task<T> SafeGet<T>(Func<Task<T>> factory, string kind, int kinopoiskId)
            where T : class, new()
        {
            try
            {
                return await factory().ConfigureAwait(false) ?? new T();
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Kinopoisk {Kind} request failed for {Id}", kind, kinopoiskId);
                return new T();
            }
        }
    }
}
