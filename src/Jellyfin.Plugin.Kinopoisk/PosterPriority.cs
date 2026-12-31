using System;
using System.Collections.Generic;
using System.Linq;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;

namespace Jellyfin.Plugin.Kinopoisk
{
    internal static class PosterPriority
    {
        public static bool HasLocalizedKinopoiskPoster(IEnumerable<RemoteImageInfo> images)
            => images != null && images.Any(IsLocalizedKinopoiskPoster);

        public static IReadOnlyList<RemoteImageInfo> Order(IEnumerable<RemoteImageInfo> images)
        {
            var list = images?.Where(i => i != null).ToList() ?? new List<RemoteImageInfo>();
            var primary = list.Where(i => i.Type == ImageType.Primary)
                .Select((image, index) => (image, index))
                .OrderBy(x => Rank(x.image))
                .ThenBy(x => x.index)
                .Select(x => x.image);
            var others = list.Where(i => i.Type != ImageType.Primary);
            return primary.Concat(others).ToList();
        }

        private static bool IsLocalizedKinopoiskPoster(RemoteImageInfo image)
            => image != null
                && image.Type == ImageType.Primary
                && string.Equals(image.ProviderName, Constants.ProviderName, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(image.Url)
                && image.Url.IndexOf("no-poster", StringComparison.OrdinalIgnoreCase) < 0;

        private static int Rank(RemoteImageInfo image)
        {
            if (IsLocalizedKinopoiskPoster(image))
                return 0;
            if (string.Equals(image.Language, Constants.ProviderMetadataLanguage, StringComparison.OrdinalIgnoreCase))
                return 1;
            return 2;
        }
    }
}
