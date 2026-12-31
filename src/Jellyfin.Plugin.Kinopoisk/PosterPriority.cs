using System;
using System.Collections.Generic;
using System.Linq;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;

namespace Jellyfin.Plugin.Kinopoisk
{
    internal static class PosterPriority
    {
        public static bool HasLocalizedKinopoiskPoster(IEnumerable<RemoteImageInfo> images, string preferredLanguage)
        {
            preferredLanguage = PosterLanguage.Normalize(preferredLanguage);
            return images != null && images.Any(i => IsLocalizedKinopoiskPoster(i, preferredLanguage));
        }

        public static IReadOnlyList<RemoteImageInfo> Order(
            IEnumerable<RemoteImageInfo> images,
            string preferredLanguage,
            bool kinopoiskLocalized)
        {
            preferredLanguage = PosterLanguage.Normalize(preferredLanguage);
            var list = images?.Where(i => i != null).ToList() ?? new List<RemoteImageInfo>();
            var primary = list.Where(i => i.Type == ImageType.Primary)
                .Select((image, index) => (image, index))
                .OrderBy(x => Rank(x.image, preferredLanguage, kinopoiskLocalized))
                .ThenBy(x => x.index)
                .Select(x => x.image);
            var others = list.Where(i => i.Type != ImageType.Primary);
            return primary.Concat(others).ToList();
        }

        private static bool IsLocalizedKinopoiskPoster(RemoteImageInfo image, string preferredLanguage)
            => image != null
                && image.Type == ImageType.Primary
                && string.Equals(image.ProviderName, Constants.ProviderName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(PosterLanguage.NormalizeOrNull(image.Language), preferredLanguage, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(image.Url)
                && image.Url.IndexOf("no-poster", StringComparison.OrdinalIgnoreCase) < 0;

        private static int Rank(RemoteImageInfo image, string preferredLanguage, bool kinopoiskLocalized)
        {
            var matchesPreferred = string.Equals(PosterLanguage.NormalizeOrNull(image.Language), preferredLanguage, StringComparison.OrdinalIgnoreCase);

            if (kinopoiskLocalized && IsLocalizedKinopoiskPoster(image, preferredLanguage))
                return 0;
            if (matchesPreferred && string.Equals(image.ProviderName, "TMDB", StringComparison.OrdinalIgnoreCase))
                return kinopoiskLocalized ? 1 : 0;
            if (matchesPreferred)
                return kinopoiskLocalized ? 2 : 1;
            if (string.Equals(image.ProviderName, Constants.ProviderName, StringComparison.OrdinalIgnoreCase))
                return 3;
            return 4;
        }
    }
}
