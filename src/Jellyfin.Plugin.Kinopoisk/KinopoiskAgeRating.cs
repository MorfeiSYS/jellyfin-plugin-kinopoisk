using System;
using System.Globalization;
using System.Text.RegularExpressions;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.Kinopoisk
{
    public static partial class KinopoiskAgeRating
    {
        private static readonly Regex DigitsRegex = DigitsPattern();

        public static bool TryParseRatingAgeLimits(string raw, out int age)
        {
            age = 0;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            var normalized = raw.Trim().TrimEnd('+');
            if (int.TryParse(normalized, NumberStyles.None, CultureInfo.InvariantCulture, out age))
                return true;

            var match = DigitsRegex.Match(normalized);
            if (!match.Success)
                return false;

            return int.TryParse(match.Value, NumberStyles.None, CultureInfo.InvariantCulture, out age);
        }

        public static string FormatAgeRatingLabel(int age) => $"{age}+";

        public static AgeRatingColorBucket GetColorBucket(int age)
        {
            if (age <= 6)
                return AgeRatingColorBucket.Green;
            if (age <= 16)
                return AgeRatingColorBucket.Yellow;
            return AgeRatingColorBucket.Red;
        }

        /// <summary>
        /// Plain-text colored marker for Jellyfin list/grid views (HTML in OfficialRating is escaped there).
        /// </summary>
        public static string ToColoredOfficialRatingLabel(int age)
        {
            var label = FormatAgeRatingLabel(age);
            var marker = GetColorBucket(age) switch
            {
                AgeRatingColorBucket.Green => "\U0001F7E2",
                AgeRatingColorBucket.Yellow => "\U0001F7E1",
                _ => "\U0001F7E5",
            };

            return $"{marker} {label}";
        }

        public static void ApplyAgeRating(BaseItem dst, string ratingAgeLimits, bool colorize)
        {
            if (!TryParseRatingAgeLimits(ratingAgeLimits, out var age))
                return;

            var label = FormatAgeRatingLabel(age);
            dst.CustomRating = label;
            dst.OfficialRating = colorize
                ? ToColoredOfficialRatingLabel(age)
                : label;
        }

        [GeneratedRegex(@"\d+")]
        private static partial Regex DigitsPattern();
    }

    public enum AgeRatingColorBucket
    {
        Green,
        Yellow,
        Red
    }
}