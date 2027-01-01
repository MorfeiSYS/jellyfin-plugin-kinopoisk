using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KinopoiskUnofficialInfo.ApiClient;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;
using Microsoft.Extensions.Logging;
using Jellyfin.Data.Enums;
using Jellyfin.Extensions;

namespace Jellyfin.Plugin.Kinopoisk
{
    public static class ApiModelExtensions
    {
        public static RemoteSearchResult ToRemoteSearchResult(this Film src)
        {
            if (src is null)
                return null;

            var res = new RemoteSearchResult() {
                Name = src.GetLocalName(),
                ImageUrl = AllowedImageUrl(src.PosterUrl),
                PremiereDate = src.GetPremiereDate(),
                Overview = src.Description,
                SearchProviderName = Constants.ProviderName
            };
            res.SetProviderId(Constants.ProviderId, Convert.ToString(src.KinopoiskId));

            return res;
        }

        public static IEnumerable<RemoteSearchResult> ToRemoteSearchResults(this FilmSearchResponse src, ILogger logger)
        {
            if (src?.Films is null)
                return Enumerable.Empty<RemoteSearchResult>();

            return src.Films
                .Select(s => s.ToRemoteSearchResult(logger))
                .Where(s => s != null);
        }

        public static RemoteSearchResult ToRemoteSearchResult(this FilmSearchResponse_films src, ILogger logger)
        {
            try {
                if (src is null)
                    return null;

                var res = new RemoteSearchResult() {
                    Name = src.GetLocalName(),
                    ImageUrl = AllowedImageUrl(src.PosterUrl),
                    PremiereDate = src.GetPremiereDate(),
                    Overview = src.Description,
                    SearchProviderName = Constants.ProviderName
                };
                res.SetProviderId(Constants.ProviderId, Convert.ToString(src.FilmId));

                return res;
            }
            catch (Exception e) {
                logger.LogError(e, "Exception during parse");
                return null;
            }
        }

        public static Series ToSeries(this Film src)
        {
            if (src is null)
                return null;

            var res = new Series();

            FillCommonFilmInfo(src, res);

            if (src.EndYear > 1900)
                res.EndDate = new DateTime(src.EndYear, 12, 31);
            res.Status = src.Completed ? SeriesStatus.Ended : SeriesStatus.Continuing;

            return res;
        }

        public static Movie ToMovie(this Film src)
        {
            if (src is null)
                return null;

            var res = new Movie();

            FillCommonFilmInfo(src, res);

            return res;
        }

        private static void FillCommonFilmInfo(Film src, BaseItem dst)
        {
            dst.SetProviderId(Constants.ProviderId, Convert.ToString(src.KinopoiskId));
            dst.Name = src.GetLocalName();
            dst.OriginalTitle = src.GetOriginalNameIfNotSame();
            dst.PremiereDate = src.GetPremiereDate();
            if (1900 < src.Year)
                dst.ProductionYear = src.Year;
            if (src.FilmLength > 0)
                dst.RunTimeTicks = TimeSpan.FromMinutes(src.FilmLength).Ticks;
            if (!string.IsNullOrWhiteSpace(src.Slogan))
                dst.Tagline = src.Slogan;
            dst.Overview = src.Description;
            if (src.Countries != null)
                dst.ProductionLocations = src.Countries.Select(c => c.Country1).ToArray();
            if (src.Genres != null)
                foreach(var genre in src.Genres.Select(c => c.Genre1))
                    dst.AddGenre(genre);
            var colorizeAgeRating = Plugin.Instance?.Configuration?.ColorizeAgeRating ?? true;
            if (!string.IsNullOrEmpty(src.RatingAgeLimits))
            {
                KinopoiskAgeRating.ApplyAgeRating(dst, src.RatingAgeLimits, colorizeAgeRating);
                if (string.IsNullOrEmpty(dst.OfficialRating))
                    dst.OfficialRating = src.RatingMpaa;
            }
            else
                dst.OfficialRating = src.RatingMpaa;

            KinopoiskAgeRating.SanitizeLegacyOfficialRating(dst, colorizeAgeRating);

            dst.CommunityRating = (float)src.RatingKinopoisk;
            if (dst.CommunityRating < 0.1)
                dst.CommunityRating = (float)src.RatingImdb;
            if (dst.CommunityRating < 0.1)
                dst.CommunityRating = null;
            dst.CriticRating = src.GetCriticRatingAsTenPointBased();

            if (!string.IsNullOrWhiteSpace(src.ImdbId))
                dst.SetProviderId(MetadataProvider.Imdb, src.ImdbId);
        }

        public static void ApplyDistributions(this BaseItem dst, DistributionResponse distributions)
        {
            if (dst is null || distributions?.Items is null || distributions.Items.Count < 1)
                return;

            DateTime? premiere = null;
            var studios = new List<string>();

            foreach (var item in distributions.Items)
            {
                if (item is null)
                    continue;

                if (item.Companies != null)
                {
                    foreach (var company in item.Companies)
                    {
                        if (!string.IsNullOrWhiteSpace(company?.Name) && !studios.Contains(company.Name))
                            studios.Add(company.Name);
                    }
                }

                if (string.IsNullOrWhiteSpace(item.Date) || !DateTime.TryParse(item.Date, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
                    continue;

                if (item.Type == DistributionType.WORLD_PREMIER || item.Type == DistributionType.PREMIERE)
                {
                    if (premiere is null || date < premiere)
                        premiere = date;
                }
                else if (premiere is null && item.Country?.Country1 == "Россия")
                {
                    premiere = date;
                }
            }

            if (premiere.HasValue)
                dst.PremiereDate = premiere;

            if (studios.Count > 0)
                dst.Studios = studios.ToArray();
        }

        public static MediaBrowser.Controller.Entities.TV.Episode ToEpisode(
            this KinopoiskUnofficialInfo.ApiClient.Episode src,
            int? runtimeMinutes)
        {
            if (src is null)
                return null;

            var name = src.NameRu;
            if (string.IsNullOrWhiteSpace(name))
                name = src.NameEn;

            var res = new MediaBrowser.Controller.Entities.TV.Episode
            {
                Name = name,
                IndexNumber = src.EpisodeNumber,
                ParentIndexNumber = src.SeasonNumber,
                Overview = src.Synopsis
            };

            if (!string.IsNullOrWhiteSpace(src.ReleaseDate)
                && DateTime.TryParse(src.ReleaseDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var premiere))
            {
                res.PremiereDate = premiere;
                res.ProductionYear = premiere.Year;
            }

            if (runtimeMinutes.GetValueOrDefault() > 0)
                res.RunTimeTicks = TimeSpan.FromMinutes(runtimeMinutes.Value).Ticks;

            return res;
        }

        public static float? GetCriticRatingAsTenPointBased(this Film src)
        {
            if (src is null)
                return null;

            if (src.RatingRfCritics > 0.0)
                return (float)src.RatingRfCritics;

            if (src.RatingFilmCritics > 0.0)
                return (float)src.RatingFilmCritics;

            return null;
        }

        public static IEnumerable<RemoteImageInfo> ToRemoteImageInfos(this Film src)
            => ToRemoteImageInfos(src, null, null, null, null, null);

        public static IEnumerable<RemoteImageInfo> ToRemoteImageInfos(
            this Film src,
            FilmFrameResponse frames,
            FilmImagesResponse posters,
            FilmImagesResponse stills,
            FilmImagesResponse wallpapers,
            FilmImagesResponse covers,
            FilmImagesResponse fanArt = null,
            string posterLanguage = null)
        {
            var res = new List<RemoteImageInfo>();
            if (src is null && frames is null && posters is null && stills is null && wallpapers is null && covers is null && fanArt is null)
                return res;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Add(ImageType type, string url)
            {
                url = AllowedImageUrl(url);
                if (string.IsNullOrWhiteSpace(url) || url.Contains("no-poster", StringComparison.OrdinalIgnoreCase))
                    return;
                if (!seen.Add($"{type}|{url}"))
                    return;

                res.Add(new RemoteImageInfo
                {
                    Type = type,
                    Url = url,
                    Language = type == ImageType.Primary ? posterLanguage : Constants.ProviderMetadataLanguage,
                    ProviderName = Constants.ProviderName
                });
            }

            Add(ImageType.Primary, src?.PosterUrl);
            if (src?.KinopoiskId > 0)
                Add(ImageType.Primary, $"https://kinopoiskapiunofficial.tech/images/posters/kp/{src.KinopoiskId}.jpg");
            AddImageItems(posters, ImageType.Primary, Add);
            AddFrames(frames, Add);
            AddImageItems(stills, ImageType.Backdrop, Add);
            AddImageItems(wallpapers, ImageType.Backdrop, Add);
            AddImageItems(fanArt, ImageType.Backdrop, Add);
            AddImageItems(covers, ImageType.Banner, Add);

            return res;
        }

        private static void AddFrames(FilmFrameResponse frames, Action<ImageType, string> add)
        {
            if (frames?.Frames is null)
                return;

            foreach (var frame in frames.Frames)
            {
                add(ImageType.Backdrop, frame?.Image);
                add(ImageType.Thumb, frame?.Image);
            }
        }

        private static void AddImageItems(FilmImagesResponse images, ImageType type, Action<ImageType, string> add)
        {
            if (images?.Items is null)
                return;

            foreach (var item in images.Items)
                add(type, item?.ImageUrl);
        }

        // public static IEnumerable<RemoteImageInfo> ToRemoteImageInfos(this IEnumerable<Images_posters> src, ImageType imageType)
        // {
        //     return src.Select(s => s.ToRemoteImageInfo(imageType))
        //         .Where(s => s != null);
        // }

        // public static RemoteImageInfo ToRemoteImageInfo(this Images_posters src, ImageType imageType)
        // {
        //     if (src is null)
        //         return null;

        //     return new RemoteImageInfo(){
        //         Type = imageType,
        //         Url = src.Url,
        //         Language = src.Language,
        //         Height = src.Height,
        //         Width = src.Width,
        //         ProviderName = Constants.ProviderName
        //     };
        // }

        public static IReadOnlyList<MediaUrl> ToMediaUrls(this VideoResponse src)
        {
            if (src is null || src.Items is null || src.Items.Count < 1)
                return null;

            return src.Items.Select(t => t.ToMediaUrl())
                .Where(mu => mu != null)
                .ToList();
        }

        public static MediaUrl ToMediaUrl(this VideoResponse_items src) {
            if (src is null || !VideoResponse_itemsSite.YOUTUBE.Equals(src.Site))
                return null;

            var url = src.Url.SanitizeYoutubeLink();
            if (string.IsNullOrEmpty(url))
                return null;

            return new MediaUrl
            {
                Name = src.Name,
                Url = url
            };
        }

        public static string SanitizeYoutubeLink(this string src)
        {
            // Jellyfin web currently recognizes only https://www.youtube.com/watch?v=xxx links
            if (!RemoteUrlGuard.TryCreateHttpUri(src, out var uri))
                return null;

            var host = uri.Host.TrimEnd('.').ToLowerInvariant();
            string videoId = null;
            if (host == "youtu.be")
            {
                videoId = uri.AbsolutePath.Trim('/').Split('/')[0];
            }
            else if (host == "youtube.com" || host == "www.youtube.com" || host == "m.youtube.com" || host == "youtube-nocookie.com" || host == "www.youtube-nocookie.com")
            {
                videoId = ReadQueryValue(uri.Query, "v");
                if (string.IsNullOrEmpty(videoId))
                {
                    var parts = uri.AbsolutePath.Trim('/').Split('/');
                    if (parts.Length >= 2 && (parts[0] == "embed" || parts[0] == "v" || parts[0] == "shorts"))
                        videoId = parts[1];
                }
            }

            if (string.IsNullOrEmpty(videoId))
                return null;

            var amp = videoId.IndexOf('&');
            if (amp >= 0)
                videoId = videoId.Substring(0, amp);

            if (!IsYoutubeVideoId(videoId))
                return null;

            return "https://www.youtube.com/watch?v=" + videoId;
        }

        public static RemoteImageInfo ToRemoteImageInfo(this PersonResponse src)
        {
            var url = AllowedImageUrl(src?.PosterUrl);
            if (src is null || string.IsNullOrEmpty(url))
                return null;

            return new RemoteImageInfo(){
                Type = ImageType.Primary,
                Url = url,
                ProviderName = Constants.ProviderName
            };
        }

        private static string AllowedImageUrl(string url)
            => RemoteUrlGuard.TryNormalizeImageUrl(url, out var normalized) ? normalized : null;

        private static string ReadQueryValue(string query, string key)
        {
            if (string.IsNullOrEmpty(query))
                return null;

            foreach (var part in query.TrimStart('?').Split('&'))
            {
                var pair = part.Split(new[] { '=' }, 2);
                if (pair.Length == 2 && string.Equals(pair[0], key, StringComparison.OrdinalIgnoreCase))
                    return Uri.UnescapeDataString(pair[1]);
            }

            return null;
        }

        private static bool IsYoutubeVideoId(string videoId)
        {
            if (string.IsNullOrEmpty(videoId) || videoId.Length < 6 || videoId.Length > 20)
                return false;

            foreach (var ch in videoId)
            {
                if (!(char.IsLetterOrDigit(ch) || ch == '-' || ch == '_'))
                    return false;
            }

            return true;
        }

        public static PersonInfo ToPersonInfo(this StaffResponse src)
        {
            if (src is null)
                return null;

            var res = new PersonInfo()
            {
                Name = src.NameRu,
                ImageUrl = AllowedImageUrl(src.PosterUrl),
                Role = src.ProfessionText ?? null,
                Type = src.ProfessionKey.ToPersonType()
            };
            if (string.IsNullOrWhiteSpace(res.Name))
                res.Name = src.NameEn ?? string.Empty;
            if (src.AdditionalProperties.TryGetValue("description", out var description))
                res.Role = description as string;

            res.SetProviderId(Constants.ProviderId, Convert.ToString(src.StaffId));

            return res;
        }

        public static IEnumerable<PersonInfo> ToPersonInfos(this ICollection<StaffResponse> src)
        {
            var res = (src ?? Array.Empty<StaffResponse>()).Select(s => s.ToPersonInfo())
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.Name))
                .ToArray();

            var i = 0;
            foreach(var item in res)
                item.SortOrder = ++i;

            return res;
        }

        public static PersonKind ToPersonType(this StaffResponseProfessionKey src)
        {
            return src switch
            {
                StaffResponseProfessionKey.ACTOR => PersonKind.Actor,
                StaffResponseProfessionKey.DIRECTOR
                    or StaffResponseProfessionKey.VOICE_DIRECTOR
                    or StaffResponseProfessionKey.OPERATOR => PersonKind.Director,
                StaffResponseProfessionKey.WRITER => PersonKind.Writer,
                StaffResponseProfessionKey.COMPOSER => PersonKind.Composer,
                StaffResponseProfessionKey.PRODUCER
                    or StaffResponseProfessionKey.PRODUCER_USSR => PersonKind.Producer,
                StaffResponseProfessionKey.EDITOR => PersonKind.Editor,
                StaffResponseProfessionKey.TRANSLATOR => PersonKind.Translator,
                _ => PersonKind.Unknown,
            };
        }

        public static DateTime? ParseDate(this string src){
            if (src == null)
                return null;

            if (DateTime.TryParseExact(src, "o", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var res))
                return res;

            return null;
        }

        public static DateTime? GetPremiereDate(this Film src)
        {
            // var res = src.IsRussianSpokenOriginated()
            //     ? src.PremiereRu.ParseDate()
            //     : src.PremiereWorld.ParseDate();
            // if (src.PremiereRu.ParseDate() < res)
            //     res = src.PremiereRu.ParseDate();
            // if (src.PremiereWorld.ParseDate() < res)
            //     res = src.PremiereWorld.ParseDate();
            // if (src.PremiereDigital.ParseDate() < res)
            //     res = src.PremiereDigital.ParseDate();
            // if (src.PremiereDvd.ParseDate() < res)
            //     res = src.PremiereDvd.ParseDate();
            // if (src.PremiereBluRay.ParseDate() < res)
            //     res = src.PremiereBluRay.ParseDate();

            // if (res.HasValue)
            //     return res;

            if (src.Year > 1900)
                return new DateTime(src.Year, 1, 1);

            return null;
        }

        public static DateTime? GetPremiereDate(this FilmSearchResponse_films src)
        {
            var firstYear = GetFirstYear(src.Year);
            if (firstYear != null)
                return new DateTime(firstYear.Value, 1, 1);

            return null;
        }

        public static string GetLocalName(this Film src)
        {
            var res = src?.NameRu;
            if (string.IsNullOrWhiteSpace(res))
                res = src?.NameOriginal;
            if (string.IsNullOrWhiteSpace(res))
                res = src?.NameEn;
            return res;
        }

        public static string GetLocalName(this FilmSearchResponse_films src)
        {
            var res = src?.NameRu;
            if (string.IsNullOrWhiteSpace(res))
                res = src?.NameEn;
            return res;
        }

        public static string GetOriginalName(this Film src)
            => src?.NameOriginal ??
                (src.IsRussianSpokenOriginated()
                    ? src?.NameRu
                    : src?.NameEn);

        public static string GetOriginalNameIfNotSame(this Film src)
        {
            var localName = src.GetLocalName();
            var originalName = src.GetOriginalName();
            if (!string.IsNullOrWhiteSpace(originalName) && !string.Equals(localName, originalName))
                return originalName;

            return string.Empty;
        }

        public static bool IsRussianSpokenOriginated(this Film src)
            => src?.Countries?.IsRussianSpokenOriginated() ?? false;

        public static bool IsRussianSpokenOriginated(this IEnumerable<Country> src)
        {
            if (src is null)
                return false;

            foreach(var country in src)
                switch(country.Country1)
                {
                    case "Россия":
                        return true;
                }

            return false;
        }

        public static int? GetFirstYear(string years)
        {
            if (string.IsNullOrWhiteSpace(years) || years.ToLower() == "null")
                return null;

            years = years.Trim();

            if (int.TryParse(years, out var res))
                return res;

            var i = 0;
            while (true) {
                if (i > 4)
                    return null;
                if (!char.IsDigit(years[i]))
                    break;
                i++;
            }

            return Convert.ToInt32(years.Substring(0, i));
        }

        public static bool IsСontinuing(string years)
            => years?.EndsWith("-...") ?? false;

        public static int? GetLastYear(string years)
        {
            if (string.IsNullOrWhiteSpace(years))
                return null;

            years = years.Trim();

            if (int.TryParse(years, out var res))
                return res;

            var i = 0;
            int startindex() => years.Length - 1 - i;
            while (true) {
                if (i > 4)
                    return null;
                if (!char.IsDigit(years[startindex()]))
                {
                    i--;
                    break;
                }
                i++;
            }

            return i > 0
                ? (int?)Convert.ToInt32(years[startindex()..])
                : null;
        }

        public static Person ToPerson(this PersonResponse src)
        {
            if (src is null)
                return null;

            var res = new Person()
            {
                Name = src.GetLocalName(),
                PremiereDate = src.Birthday.ParseDate(),
                EndDate = src.Death.ParseDate()
            };

            if (!string.IsNullOrWhiteSpace(src.Birthplace))
                res.ProductionLocations = new[] { src.Birthplace };

            return res;
        }

        public static string GetLocalName(this PersonResponse src)
        {
            var res = src?.NameRu;
            if (string.IsNullOrWhiteSpace(res))
                res = src?.NameEn;
            return res;
        }
    }
}
