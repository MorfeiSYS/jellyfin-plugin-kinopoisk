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
        public void ApplyAgeRating_ColorMode_UsesHtmlOfficialRating()
        {
            var movie = new Movie();
            KinopoiskAgeRating.ApplyAgeRating(movie, "age18", colorize: true);

            Assert.Equal("18+", movie.CustomRating);
            Assert.Contains("kinopoisk-age-red", movie.OfficialRating);
            Assert.Contains("18+", movie.OfficialRating);
            Assert.DoesNotContain("age18", movie.OfficialRating);
        }
    }
}