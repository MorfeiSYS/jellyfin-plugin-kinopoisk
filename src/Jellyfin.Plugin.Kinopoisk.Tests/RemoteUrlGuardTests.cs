using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Model.Entities;
using Jellyfin.Plugin.Kinopoisk.Model;
using System.Linq;
using Xunit;

namespace Jellyfin.Plugin.Kinopoisk.Tests
{
    public class RemoteUrlGuardTests
    {
        [Theory]
        [InlineData("https://kinopoiskapiunofficial.tech/images/posters/kp/1.jpg", true)]
        [InlineData("http://avatars.mds.yandex.net/get-kinopoisk-image/1", true)]
        [InlineData("https://st.kp.yandex.net/images/film.jpg", true)]
        [InlineData("https://image.tmdb.org/t/p/original/poster.jpg", true)]
        [InlineData("https://assets.fanart.tv/fanart/movies/1/movieposter/a.jpg", true)]
        [InlineData("https://is1-ssl.mzstatic.com/image/thumb/a.jpg", true)]
        [InlineData("https://example.com/image.jpg", false)]
        [InlineData("https://127.0.0.1/image.jpg", false)]
        [InlineData("file:///etc/passwd", false)]
        [InlineData("https://user:pass@kinopoisk.ru/image.jpg", false)]
        public void TryNormalizeImageUrlAllowsOnlyKnownHosts(string url, bool allowed)
        {
            Assert.Equal(allowed, RemoteUrlGuard.TryNormalizeImageUrl(url, out _));
        }

        [Fact]
        public void ExternalUrlsRequireNumericProviderId()
        {
            var provider = new KinopoiskExternalUrlProvider();
            var movie = new Movie();
            movie.SetProviderId(Constants.ProviderId, "326");
            Assert.Equal("https://www.kinopoisk.ru/film/326/", provider.GetExternalUrls(movie).Single());

            movie.SetProviderId(Constants.ProviderId, "326/../admin");
            Assert.Empty(provider.GetExternalUrls(movie));

            var person = new Person();
            person.SetProviderId(Constants.ProviderId, "abc");
            Assert.Empty(provider.GetExternalUrls(person));
        }
    }
}
