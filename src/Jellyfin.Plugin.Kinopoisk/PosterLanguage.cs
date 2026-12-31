using System;
using KinopoiskUnofficialInfo.ApiClient;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.Kinopoisk
{
    internal static class PosterLanguage
    {
        public static string Normalize(string language)
        {
            var normalized = NormalizeOrNull(language);
            return string.IsNullOrWhiteSpace(normalized) ? Constants.ProviderMetadataLanguage : normalized;
        }

        public static string NormalizeOrNull(string language)
        {
            if (string.IsNullOrWhiteSpace(language))
                return null;

            language = language.Trim();
            var sep = language.IndexOfAny(new[] { '-', '_' });
            if (sep > 0)
                language = language.Substring(0, sep);
            return language.ToLowerInvariant();
        }

        public static string FromItem(BaseItem item)
        {
            try
            {
                return Normalize(item?.GetPreferredMetadataLanguage());
            }
            catch
            {
                return Constants.ProviderMetadataLanguage;
            }
        }

        public static string ToTmdbLocale(string language)
        {
            language = Normalize(language);
            return language == "ru" ? "ru-RU" : language;
        }

        public static bool IsRussianProduction(Film film)
        {
            if (film?.Countries != null)
            {
                foreach (var country in film.Countries)
                {
                    if (IsRussianCountry(country?.Country1))
                        return true;
                }
            }

            return film != null
                && string.IsNullOrWhiteSpace(film.NameOriginal)
                && string.IsNullOrWhiteSpace(film.NameEn)
                && !string.IsNullOrWhiteSpace(film.NameRu);
        }

        public static string KinopoiskPosterLanguage(Film film, string preferredLanguage)
        {
            preferredLanguage = Normalize(preferredLanguage);
            if (preferredLanguage == "ru" && IsRussianProduction(film))
                return "ru";
            return null;
        }

        private static bool IsRussianCountry(string country)
        {
            if (string.IsNullOrWhiteSpace(country))
                return false;

            country = country.Trim();
            return country.Equals("Россия", StringComparison.OrdinalIgnoreCase)
                || country.Equals("СССР", StringComparison.OrdinalIgnoreCase)
                || country.Equals("Российская империя", StringComparison.OrdinalIgnoreCase)
                || country.Equals("Russia", StringComparison.OrdinalIgnoreCase)
                || country.Equals("Soviet Union", StringComparison.OrdinalIgnoreCase);
        }
    }
}
