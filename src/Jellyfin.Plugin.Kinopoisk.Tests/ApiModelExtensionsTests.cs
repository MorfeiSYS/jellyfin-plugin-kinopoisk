using System;
using System.Collections.Generic;
using System.Linq;
using KinopoiskUnofficialInfo.ApiClient;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Model.Entities;
using Xunit;

namespace Jellyfin.Plugin.Kinopoisk.Tests
{
    public class ApiModelExtensionsTests
    {
        [Fact]
        public void ToPersonInfosShouldSkipPersonsWithoutNames()
        {
            var staff = new List<StaffResponse>
            {
                CreateStaff(1, "Иван Иванов", string.Empty),
                CreateStaff(2, string.Empty, string.Empty),
                CreateStaff(3, "   ", "   "),
                CreateStaff(4, string.Empty, "John Smith")
            };

            var result = staff.ToPersonInfos().ToArray();

            Assert.Equal(2, result.Length);
            Assert.Equal("Иван Иванов", result[0].Name);
            Assert.Equal(1, result[0].SortOrder);
            Assert.Equal("John Smith", result[1].Name);
            Assert.Equal(2, result[1].SortOrder);
        }

        [Fact]
        public void ToRemoteImageInfosShouldMapPosterFramesAndGallery()
        {
            var film = new Film
            {
                KinopoiskId = 326,
                PosterUrl = "https://kinopoiskapiunofficial.tech/images/posters/kp/poster.jpg"
            };
            var frames = new FilmFrameResponse
            {
                Frames = new[]
                {
                    new FilmFrameResponse_frames { Image = "https://avatars.mds.yandex.net/get-kinopoisk-image/frame.jpg" }
                }
            };
            var posters = Images("https://kinopoiskapiunofficial.tech/images/posters/kp/poster-alt.jpg");
            var stills = Images("https://avatars.mds.yandex.net/get-kinopoisk-image/still.jpg");
            var wallpapers = Images("https://st.kp.yandex.net/images/wall.jpg");
            var covers = Images("https://kinopoiskapiunofficial.tech/images/cover.jpg");
            var fanArt = Images("https://avatars.mds.yandex.net/get-kinopoisk-image/fan.jpg");

            var images = film.ToRemoteImageInfos(frames, posters, stills, wallpapers, covers, fanArt).ToArray();

            Assert.Contains(images, i => i.Type == ImageType.Primary && i.Url.Contains("poster.jpg"));
            Assert.Contains(images, i => i.Type == ImageType.Primary && i.Url.Contains("/kp/326.jpg"));
            Assert.Contains(images, i => i.Type == ImageType.Primary && i.Url.Contains("poster-alt.jpg"));
            Assert.Contains(images, i => i.Type == ImageType.Backdrop && i.Url.Contains("frame.jpg"));
            Assert.Contains(images, i => i.Type == ImageType.Thumb && i.Url.Contains("frame.jpg"));
            Assert.Contains(images, i => i.Type == ImageType.Backdrop && i.Url.Contains("still.jpg"));
            Assert.Contains(images, i => i.Type == ImageType.Backdrop && i.Url.Contains("wall.jpg"));
            Assert.Contains(images, i => i.Type == ImageType.Backdrop && i.Url.Contains("fan.jpg"));
            Assert.Contains(images, i => i.Type == ImageType.Banner && i.Url.Contains("cover.jpg"));
        }

        [Fact]
        public void ToRemoteImageInfosShouldSkipUnknownHosts()
        {
            var film = new Film
            {
                KinopoiskId = 1,
                PosterUrl = "https://example.test/poster.jpg"
            };
            var stills = Images("http://127.0.0.1/still.jpg");

            var images = film.ToRemoteImageInfos(null, null, stills, null, null).ToArray();

            Assert.DoesNotContain(images, i => i.Url.Contains("example.test") || i.Url.Contains("127.0.0.1"));
            Assert.Contains(images, i => i.Type == ImageType.Primary && i.Url.Contains("/kp/1.jpg"));
        }

        [Theory]
        [InlineData("https://youtu.be/dQw4w9wgGcQ", "https://www.youtube.com/watch?v=dQw4w9wgGcQ")]
        [InlineData("https://www.youtube.com/watch?v=dQw4w9wgGcQ", "https://www.youtube.com/watch?v=dQw4w9wgGcQ")]
        [InlineData("http://youtube.com/v/dQw4w9wgGcQ", "https://www.youtube.com/watch?v=dQw4w9wgGcQ")]
        [InlineData("https://evil.example/watch?v=dQw4w9wgGcQ", null)]
        [InlineData("javascript:alert(1)", null)]
        public void SanitizeYoutubeLinkShouldAllowOnlyYoutube(string input, string expected)
        {
            Assert.Equal(expected, input.SanitizeYoutubeLink());
        }

        [Fact]
        public void ToMovieShouldSetRuntime()
        {
            var film = new Film
            {
                KinopoiskId = 1,
                NameRu = "Тест",
                FilmLength = 117,
                Year = 1999,
                PosterUrl = "https://example.test/p.jpg"
            };

            var movie = film.ToMovie();

            Assert.Equal(TimeSpan.FromMinutes(117).Ticks, movie.RunTimeTicks);
        }

        [Fact]
        public void ApplyDistributionsShouldSetPremiereAndStudios()
        {
            var movie = new Movie();
            var distributions = new DistributionResponse
            {
                Items = new[]
                {
                    new Distribution
                    {
                        Type = DistributionType.WORLD_PREMIER,
                        Date = "1999-03-31",
                        Country = new Country { Country1 = "США" },
                        Companies = new[] { new Company { Name = "Warner Bros." } }
                    }
                }
            };

            movie.ApplyDistributions(distributions);

            Assert.Equal(new DateTime(1999, 3, 31), movie.PremiereDate?.Date);
            Assert.Contains("Warner Bros.", movie.Studios);
        }

        [Fact]
        public void ToEpisodeShouldMapNamesAndNumbers()
        {
            var source = new KinopoiskUnofficialInfo.ApiClient.Episode
            {
                SeasonNumber = 2,
                EpisodeNumber = 5,
                NameRu = "Серия",
                NameEn = "Episode",
                Synopsis = "Описание",
                ReleaseDate = "2011-04-17"
            };

            var episode = source.ToEpisode(45);

            Assert.Equal("Серия", episode.Name);
            Assert.Equal(2, episode.ParentIndexNumber);
            Assert.Equal(5, episode.IndexNumber);
            Assert.Equal("Описание", episode.Overview);
            Assert.Equal(new DateTime(2011, 4, 17), episode.PremiereDate?.Date);
            Assert.Equal(TimeSpan.FromMinutes(45).Ticks, episode.RunTimeTicks);
        }

        private static FilmImagesResponse Images(string url)
            => new FilmImagesResponse
            {
                Items = new List<FilmImageItem> { new FilmImageItem { ImageUrl = url } }
            };

        private static StaffResponse CreateStaff(
            int id,
            string nameRu,
            string nameEn)
        {
            return new StaffResponse
            {
                StaffId = id,
                NameRu = nameRu,
                NameEn = nameEn,
                PosterUrl = string.Empty,
                ProfessionText = "Актёр",
                ProfessionKey = StaffResponseProfessionKey.ACTOR
            };
        }
    }
}
