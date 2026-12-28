using MediaBrowser.Controller.Entities.Movies;
using Xunit;

namespace Jellyfin.Plugin.Kinopoisk.Tests
{
    public class KinopoiskAgeRatingTests
    {
        [Theory]
        [InlineData("age18", 18)]
        [InlineData("age12", 12)]
        [InlineData("age0", 0)]
        [InlineData("18+", 18)]
        [InlineData("6+", 6)]
        public void TryParseRatingAgeLimits_ParsesKinopoiskValues(string raw, int expected)
        {
            Assert.True(KinopoiskAgeRating.TryParseRatingAgeLimits(raw, out var age));
            Assert.Equal(expected, age);
            Assert.Equal($"{expected}+", KinopoiskAgeRating.FormatAgeRatingLabel(age));
        }

        [Theory]
        [InlineData(6, AgeRatingColorBucket.Green)]
        [InlineData(0, AgeRatingColorBucket.Green)]
        [InlineData(7, AgeRatingColorBucket.Yellow)]
        [InlineData(16, AgeRatingColorBucket.Yellow)]
        [InlineData(17, AgeRatingColorBucket.Red)]
        [InlineData(18, AgeRatingColorBucket.Red)]
        public void GetColorBucket_UsesExpectedThresholds(int age, AgeRatingColorBucket bucket)
        {
            Assert.Equal(bucket, KinopoiskAgeRating.GetColorBucket(age));
        }

        [Fact]
        public void ApplyAgeRating_PlainMode_SetsCustomAndOfficialRating()
        {
            var movie = new Movie();
            KinopoiskAgeRating.ApplyAgeRating(movie, "age18", colorize: false);

            Assert.Equal("18+", movie.CustomRating);
            Assert.Equal("18+", movie.OfficialRating);
        }

        [Fact]
        public void ApplyAgeRating_ColorMode_UsesPlainTextColoredMarker()
        {
            var movie = new Movie();
            KinopoiskAgeRating.ApplyAgeRating(movie, "age18", colorize: true);

            Assert.Equal("18+", movie.CustomRating);
            Assert.Equal("\U0001F7E5 18+", movie.OfficialRating);
            Assert.DoesNotContain('<', movie.OfficialRating);
        }

        [Theory]
        [InlineData(6, "\U0001F7E2 6+")]
        [InlineData(12, "\U0001F7E1 12+")]
        [InlineData(18, "\U0001F7E5 18+")]
        public void ToColoredOfficialRatingLabel_UsesEmojiMarkers(int age, string expected)
        {
            Assert.Equal(expected, KinopoiskAgeRating.ToColoredOfficialRatingLabel(age));
        }

        [Fact]
        public void SanitizeLegacyOfficialRating_ReplacesHtmlWithEmojiLabel()
        {
            var movie = new Movie
            {
                OfficialRating = "<span class=\"kinopoisk-age-rating kinopoisk-age-red\" style=\"background:#e74c3c;color:#ffffff\">18+</span>"
            };

            KinopoiskAgeRating.SanitizeLegacyOfficialRating(movie, colorize: true);

            Assert.Equal("18+", movie.CustomRating);
            Assert.Equal("\U0001F7E5 18+", movie.OfficialRating);
        }
    }
}