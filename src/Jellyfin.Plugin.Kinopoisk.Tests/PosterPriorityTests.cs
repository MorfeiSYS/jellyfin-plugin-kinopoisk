using System.Linq;
using KinopoiskUnofficialInfo.ApiClient;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;
using Xunit;

namespace Jellyfin.Plugin.Kinopoisk.Tests
{
    public class PosterPriorityTests
    {
        [Fact]
        public void OrderPutsLocalizedKinopoiskPostersFirst()
        {
            var images = new[]
            {
                Poster("https://image.tmdb.org/t/p/original/en.jpg", "TMDB", "en"),
                Poster("https://image.tmdb.org/t/p/original/ru.jpg", "TMDB", "ru"),
                Poster("https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg", Constants.ProviderName, "ru"),
                new RemoteImageInfo { Type = ImageType.Backdrop, Url = "https://st.kp.yandex.net/images/wall.jpg", ProviderName = Constants.ProviderName }
            };

            var ordered = PosterPriority.Order(images, "ru", kinopoiskLocalized: true);

            Assert.Equal("https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg", ordered[0].Url);
            Assert.Equal("https://image.tmdb.org/t/p/original/ru.jpg", ordered[1].Url);
            Assert.Equal("https://image.tmdb.org/t/p/original/en.jpg", ordered[2].Url);
            Assert.Equal(ImageType.Backdrop, ordered[3].Type);
            Assert.True(PosterPriority.HasLocalizedKinopoiskPoster(images, "ru"));
        }

        [Fact]
        public void OrderPutsTmdbFirstWhenKinopoiskHasNoPreferredLanguage()
        {
            var images = new[]
            {
                Poster("https://kinopoiskapiunofficial.tech/images/posters/kp/1253633.jpg", Constants.ProviderName, null),
                Poster("https://fanart.tv/fanart/ru.jpg", "FanArt", "ru"),
                Poster("https://image.tmdb.org/t/p/original/ru.jpg", "TMDB", "ru"),
                Poster("https://image.tmdb.org/t/p/original/en.jpg", "TMDB", "en")
            };

            var ordered = PosterPriority.Order(images, "ru", kinopoiskLocalized: false);

            Assert.Equal("https://image.tmdb.org/t/p/original/ru.jpg", ordered[0].Url);
            Assert.Equal("https://fanart.tv/fanart/ru.jpg", ordered[1].Url);
            Assert.Equal("https://kinopoiskapiunofficial.tech/images/posters/kp/1253633.jpg", ordered[2].Url);
            Assert.False(PosterPriority.HasLocalizedKinopoiskPoster(images, "ru"));
        }

        [Fact]
        public void KinopoiskPosterLanguage_OnlyRussianProductionsAreTaggedRu()
        {
            var foreign = new Film
            {
                NameRu = "Ход королевы",
                NameOriginal = "The Queen's Gambit",
                Countries = new[] { new Country { Country1 = "США" } }
            };
            var russian = new Film
            {
                NameRu = "Пальма",
                Countries = new[] { new Country { Country1 = "Россия" } }
            };

            Assert.Null(PosterLanguage.KinopoiskPosterLanguage(foreign, "ru"));
            Assert.Equal("ru", PosterLanguage.KinopoiskPosterLanguage(russian, "ru-RU"));
            Assert.False(PosterLanguage.IsRussianProduction(foreign));
            Assert.True(PosterLanguage.IsRussianProduction(russian));
        }

        private static RemoteImageInfo Poster(string url, string provider, string language)
            => new RemoteImageInfo
            {
                Type = ImageType.Primary,
                Url = url,
                ProviderName = provider,
                Language = language
            };
    }
}
