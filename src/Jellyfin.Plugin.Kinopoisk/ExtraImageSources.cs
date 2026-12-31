using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Kinopoisk.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Kinopoisk
{
    public class ExtraImageSources
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<ExtraImageSources> _logger;

        public ExtraImageSources(IHttpClientFactory httpClientFactory, ILogger<ExtraImageSources> logger)
        {
            _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<IReadOnlyList<RemoteImageInfo>> GetImages(
            BaseItem item,
            string imdbId,
            bool includeTmdbPosters,
            string preferredLanguage,
            CancellationToken cancellationToken)
        {
            var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
            var result = new List<RemoteImageInfo>();
            var isSeries = item is Series;
            var tmdbId = 0;
            string tvdbId = null;
            preferredLanguage = PosterLanguage.Normalize(preferredLanguage);

            if (config.UseTmdbImages || config.UseFanArtImages || config.UseMovieManiaImages)
            {
                try
                {
                    (tmdbId, tvdbId) = await ResolveTmdb(item, imdbId, isSeries, preferredLanguage, config, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "TMDB id lookup failed for {Name}", item?.Name);
                }
            }

            if (config.UseTmdbImages && tmdbId > 0)
                await AddSafe(() => AddTmdbImages(result, tmdbId, isSeries, includeTmdbPosters, preferredLanguage, config, cancellationToken), "TMDB").ConfigureAwait(false);

            if (config.UseFanArtImages && tmdbId > 0)
                await AddSafe(() => AddFanArtImages(result, tmdbId, tvdbId, isSeries, config, cancellationToken), "FanArt").ConfigureAwait(false);

            if (config.UseITunesImages && item is Movie)
                await AddSafe(() => AddITunesImages(result, item, cancellationToken), "iTunes").ConfigureAwait(false);

            if (config.UseMovieManiaImages && tmdbId > 0 && !isSeries)
                await AddSafe(() => AddMovieManiaImages(result, tmdbId, cancellationToken), "MovieMania").ConfigureAwait(false);

            return result;
        }

        private async Task AddSafe(Func<Task> action, string source)
        {
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "{Source} image source failed", source);
            }
        }

        private async Task<(int TmdbId, string TvdbId)> ResolveTmdb(
            BaseItem item,
            string imdbId,
            bool isSeries,
            string preferredLanguage,
            PluginConfiguration config,
            CancellationToken cancellationToken)
        {
            var token = string.IsNullOrWhiteSpace(config.TmdbApiToken) ? new PluginConfiguration().TmdbApiToken : config.TmdbApiToken.Trim();
            var tmdbLocale = PosterLanguage.ToTmdbLocale(preferredLanguage);
            if (!string.IsNullOrWhiteSpace(imdbId))
            {
                var findUrl = $"https://api.themoviedb.org/3/find/{Uri.EscapeDataString(imdbId)}?api_key={Uri.EscapeDataString(token)}&external_source=imdb_id&language={Uri.EscapeDataString(tmdbLocale)}";
                using var findDoc = await GetJson(findUrl, cancellationToken).ConfigureAwait(false);
                var resultsName = isSeries ? "tv_results" : "movie_results";
                if (findDoc != null && findDoc.RootElement.TryGetProperty(resultsName, out var results) && results.GetArrayLength() > 0)
                {
                    var id = results[0].GetProperty("id").GetInt32();
                    var tvdb = isSeries ? await GetTvdbId(id, token, cancellationToken).ConfigureAwait(false) : null;
                    return (id, tvdb);
                }
            }

            var year = item?.ProductionYear;
            foreach (var query in SearchQueries(item))
            {
                var id = await SearchTmdbId(query, year, isSeries, token, tmdbLocale, cancellationToken).ConfigureAwait(false);
                if (id <= 0 && year.HasValue)
                    id = await SearchTmdbId(query, null, isSeries, token, tmdbLocale, cancellationToken).ConfigureAwait(false);
                if (id > 0)
                {
                    var tvdb = isSeries ? await GetTvdbId(id, token, cancellationToken).ConfigureAwait(false) : null;
                    return (id, tvdb);
                }
            }

            return (0, null);
        }

        private static IEnumerable<string> SearchQueries(BaseItem item)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var query in new[] { item?.Name, item?.OriginalTitle })
            {
                if (string.IsNullOrWhiteSpace(query) || !seen.Add(query.Trim()))
                    continue;
                yield return query.Trim();
            }
        }

        private async Task<int> SearchTmdbId(string query, int? year, bool isSeries, string token, string tmdbLocale, CancellationToken cancellationToken)
        {
            var searchPath = isSeries ? "tv" : "movie";
            var searchUrl = $"https://api.themoviedb.org/3/search/{searchPath}?api_key={Uri.EscapeDataString(token)}&language={Uri.EscapeDataString(tmdbLocale)}&query={Uri.EscapeDataString(query)}";
            if (year.HasValue)
                searchUrl += isSeries ? $"&first_air_date_year={year.Value}" : $"&year={year.Value}";

            using var searchDoc = await GetJson(searchUrl, cancellationToken).ConfigureAwait(false);
            if (searchDoc != null && searchDoc.RootElement.TryGetProperty("results", out var searchResults) && searchResults.GetArrayLength() > 0)
                return searchResults[0].GetProperty("id").GetInt32();

            return 0;
        }

        private async Task<string> GetTvdbId(int tmdbId, string token, CancellationToken cancellationToken)
        {
            var url = $"https://api.themoviedb.org/3/tv/{tmdbId}/external_ids?api_key={Uri.EscapeDataString(token)}";
            using var doc = await GetJson(url, cancellationToken).ConfigureAwait(false);
            if (doc != null && doc.RootElement.TryGetProperty("tvdb_id", out var tvdb) && tvdb.ValueKind == JsonValueKind.Number)
                return tvdb.GetInt32().ToString();
            return null;
        }

        private async Task AddTmdbImages(List<RemoteImageInfo> result, int tmdbId, bool isSeries, bool includeTmdbPosters, string preferredLanguage, PluginConfiguration config, CancellationToken cancellationToken)
        {
            var token = string.IsNullOrWhiteSpace(config.TmdbApiToken) ? new PluginConfiguration().TmdbApiToken : config.TmdbApiToken.Trim();
            var kind = isSeries ? "tv" : "movie";
            preferredLanguage = PosterLanguage.Normalize(preferredLanguage);
            var tmdbLocale = PosterLanguage.ToTmdbLocale(preferredLanguage);

            var url = $"https://api.themoviedb.org/3/{kind}/{tmdbId}/images?api_key={Uri.EscapeDataString(token)}&include_image_language={Uri.EscapeDataString(preferredLanguage)},en,null";
            using var doc = await GetJson(url, cancellationToken).ConfigureAwait(false);
            if (doc is null)
                return;

            if (includeTmdbPosters)
            {
                var posters = TmdbImageSelector.Select(doc.RootElement, "posters", 15, preferredLanguage)
                    .Where(p => string.Equals(PosterLanguage.NormalizeOrNull(p.Language), preferredLanguage, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var detailsUrl = $"https://api.themoviedb.org/3/{kind}/{tmdbId}?api_key={Uri.EscapeDataString(token)}&language={Uri.EscapeDataString(tmdbLocale)}";
                using (var details = await GetJson(detailsUrl, cancellationToken).ConfigureAwait(false))
                {
                    if (details != null
                        && details.RootElement.TryGetProperty("poster_path", out var posterPath)
                        && posterPath.ValueKind == JsonValueKind.String)
                    {
                        var path = posterPath.GetString();
                        var localized = posters.FirstOrDefault(p => string.Equals(p.Path, path, StringComparison.OrdinalIgnoreCase));
                        if (!string.IsNullOrWhiteSpace(localized.Path))
                        {
                            AddImage(result, ImageType.Primary, "https://image.tmdb.org/t/p/original" + localized.Path, "TMDB", preferredLanguage,
                                localized.Width, localized.Height);
                        }
                    }
                }

                AddTmdbCandidates(result, posters, ImageType.Primary);
            }

            AddTmdbCandidates(result, TmdbImageSelector.Select(doc.RootElement, "backdrops", 15, preferredLanguage), ImageType.Backdrop);
        }

        private static void AddTmdbCandidates(List<RemoteImageInfo> result, IReadOnlyList<TmdbImageSelector.Candidate> images, ImageType type)
        {
            foreach (var image in images)
            {
                AddImage(result, type, "https://image.tmdb.org/t/p/original" + image.Path, "TMDB", image.Language,
                    image.Width, image.Height);
            }
        }

        private async Task AddFanArtImages(List<RemoteImageInfo> result, int tmdbId, string tvdbId, bool isSeries, PluginConfiguration config, CancellationToken cancellationToken)
        {
            var token = string.IsNullOrWhiteSpace(config.FanArtApiToken) ? new PluginConfiguration().FanArtApiToken : config.FanArtApiToken.Trim();
            string url;
            if (isSeries)
            {
                if (string.IsNullOrWhiteSpace(tvdbId))
                    return;
                url = $"https://webservice.fanart.tv/v3/tv/{Uri.EscapeDataString(tvdbId)}?api_key={Uri.EscapeDataString(token)}";
            }
            else
            {
                url = $"https://webservice.fanart.tv/v3/movies/{tmdbId}?api_key={Uri.EscapeDataString(token)}";
            }

            using var doc = await GetJson(url, cancellationToken).ConfigureAwait(false);
            if (doc is null)
                return;

            AddFanArtArray(result, doc.RootElement, isSeries ? "tvposter" : "movieposter", ImageType.Primary);
            AddFanArtArray(result, doc.RootElement, isSeries ? "showbackground" : "moviebackground", ImageType.Backdrop);
        }

        private static void AddFanArtArray(List<RemoteImageInfo> result, JsonElement root, string property, ImageType type)
        {
            if (!root.TryGetProperty(property, out var array) || array.ValueKind != JsonValueKind.Array)
                return;

            foreach (var image in array.EnumerateArray().Take(15))
            {
                var url = image.TryGetProperty("url", out var urlEl) ? urlEl.GetString() : null;
                var lang = image.TryGetProperty("lang", out var langEl) ? langEl.GetString() : null;
                AddImage(result, type, url, "FanArt", lang, null, null);
            }
        }

        private async Task AddITunesImages(List<RemoteImageInfo> result, BaseItem item, CancellationToken cancellationToken)
        {
            var query = item.OriginalTitle ?? item.Name;
            if (string.IsNullOrWhiteSpace(query))
                return;

            var url = $"https://itunes.apple.com/search?term={Uri.EscapeDataString(query)}&country=ru&media=movie&limit=5";
            using var doc = await GetJson(url, cancellationToken).ConfigureAwait(false);
            if (doc is null || !doc.RootElement.TryGetProperty("results", out var results))
                return;

            foreach (var movie in results.EnumerateArray())
            {
                var artwork = movie.TryGetProperty("artworkUrl100", out var art) ? art.GetString() : null;
                if (string.IsNullOrWhiteSpace(artwork))
                    continue;
                var poster = artwork.Replace("100x100bb", "2100x2100bb-92");
                AddImage(result, ImageType.Primary, poster, "iTunes", "ru", null, null);
            }
        }

        private async Task AddMovieManiaImages(List<RemoteImageInfo> result, int tmdbId, CancellationToken cancellationToken)
        {
            var url = $"https://www.moviemania.io/plex/posters?type=movie&id={tmdbId}";
            using var doc = await GetJson(url, cancellationToken).ConfigureAwait(false);
            if (doc is null || !doc.RootElement.TryGetProperty("posters", out var posters) || posters.ValueKind != JsonValueKind.Array)
                return;

            foreach (var poster in posters.EnumerateArray().Take(10))
            {
                var large = poster.TryGetProperty("large", out var largeEl) ? largeEl.GetString() : null;
                AddImage(result, ImageType.Primary, large, "MovieMania", null, null, null);
            }
        }

        private async Task<JsonDocument> GetJson(string url, CancellationToken cancellationToken)
        {
            if (!RemoteUrlGuard.TryNormalizeApiUrl(url, out var normalized))
                return null;

            var client = _httpClientFactory.CreateClient(Constants.HttpClientExtra);
            HttpResponseMessage response = null;
            try
            {
                for (var hop = 0; hop < 4; hop++)
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, normalized);
                    response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                    var code = (int)response.StatusCode;
                    if (code is 301 or 302 or 303 or 307 or 308 && response.Headers.Location != null)
                    {
                        var next = response.Headers.Location.IsAbsoluteUri
                            ? response.Headers.Location
                            : new Uri(new Uri(normalized), response.Headers.Location);
                        response.Dispose();
                        response = null;
                        if (!RemoteUrlGuard.TryNormalizeApiUrl(next.AbsoluteUri, out normalized))
                            return null;
                        continue;
                    }

                    break;
                }

                if (response is null || !response.IsSuccessStatusCode)
                    return null;

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            var total = 0;
            while (true)
            {
                var read = await stream.ReadAsync(chunk.AsMemory(0, chunk.Length), cancellationToken).ConfigureAwait(false);
                if (read <= 0)
                    break;
                total += read;
                if (total > 4 * 1024 * 1024)
                    return null;
                buffer.Write(chunk, 0, read);
            }

            if (buffer.Length == 0)
                return null;

            return JsonDocument.Parse(Encoding.UTF8.GetString(buffer.ToArray()));
            }
            finally
            {
                response?.Dispose();
            }
        }

        private static void AddImage(List<RemoteImageInfo> result, ImageType type, string url, string provider, string language, int? width, int? height)
        {
            if (!RemoteUrlGuard.TryNormalizeImageUrl(url, out var normalized))
                return;
            if (result.Any(i => i.Type == type && string.Equals(i.Url, normalized, StringComparison.OrdinalIgnoreCase)))
                return;

            result.Add(new RemoteImageInfo
            {
                Type = type,
                Url = normalized,
                ProviderName = provider,
                Language = language,
                Width = width,
                Height = height
            });
        }
    }
}
