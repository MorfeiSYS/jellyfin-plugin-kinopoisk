using System.Linq;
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

            var ordered = PosterPriority.Order(images);

            Assert.Equal("https://kinopoiskapiunofficial.tech/images/posters/kp/326.jpg", ordered[0].Url);
            Assert.Equal("https://image.tmdb.org/t/p/original/ru.jpg", ordered[1].Url);
            Assert.Equal("https://image.tmdb.org/t/p/original/en.jpg", ordered[2].Url);
            Assert.Equal(ImageType.Backdrop, ordered[3].Type);
            Assert.True(PosterPriority.HasLocalizedKinopoiskPoster(images));
        }

        [Fact]
        public void HasLocalizedKinopoiskPoster_FalseWhenOnlyTmdb()
        {
            var images = new[]
            {
                Poster("https://image.tmdb.org/t/p/original/ru.jpg", "TMDB", "ru")
            };

            Assert.False(PosterPriority.HasLocalizedKinopoiskPoster(images));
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
