using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Jellyfin.Plugin.Kinopoisk
{
    internal static class TmdbImageSelector
    {
        internal readonly struct Candidate
        {
            public Candidate(string path, string language, int? width, int? height)
            {
                Path = path;
                Language = language;
                Width = width;
                Height = height;
            }

            public string Path { get; }
            public string Language { get; }
            public int? Width { get; }
            public int? Height { get; }
        }

        public static IReadOnlyList<Candidate> Select(JsonElement root, string property, int maxOtherLanguages, string preferredLanguage = "ru")
        {
            if (!root.TryGetProperty(property, out var array) || array.ValueKind != JsonValueKind.Array)
                return Array.Empty<Candidate>();

            preferredLanguage = PosterLanguage.Normalize(preferredLanguage);
            var preferred = new List<Candidate>();
            var textless = new List<Candidate>();
            var other = new List<Candidate>();

            foreach (var image in array.EnumerateArray())
            {
                if (!image.TryGetProperty("file_path", out var pathEl))
                    continue;
                var path = pathEl.GetString();
                if (string.IsNullOrWhiteSpace(path))
                    continue;

                var lang = image.TryGetProperty("iso_639_1", out var langEl) && langEl.ValueKind == JsonValueKind.String
                    ? langEl.GetString()
                    : null;
                var candidate = new Candidate(
                    path,
                    lang,
                    image.TryGetProperty("width", out var w) && w.ValueKind == JsonValueKind.Number ? w.GetInt32() : null,
                    image.TryGetProperty("height", out var h) && h.ValueKind == JsonValueKind.Number ? h.GetInt32() : null);

                if (string.Equals(PosterLanguage.NormalizeOrNull(lang), preferredLanguage, StringComparison.OrdinalIgnoreCase))
                    preferred.Add(candidate);
                else if (string.IsNullOrWhiteSpace(lang))
                    textless.Add(candidate);
                else
                    other.Add(candidate);
            }

            return preferred
                .Concat(textless.Take(maxOtherLanguages))
                .Concat(other.Take(maxOtherLanguages))
                .ToList();
        }
    }
}
