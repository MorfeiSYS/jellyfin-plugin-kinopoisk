using System.Linq;
using System.Text.Json;
using Xunit;

namespace Jellyfin.Plugin.Kinopoisk.Tests
{
    public class TmdbImageSelectorTests
    {
        [Fact]
        public void SelectKeepsAllRussianPostersAheadOfEnglish()
        {
            const string json = @"{
              ""posters"": [
                { ""file_path"": ""/en1.jpg"", ""iso_639_1"": ""en"", ""width"": 100, ""height"": 150 },
                { ""file_path"": ""/plain.jpg"", ""iso_639_1"": null, ""width"": 100, ""height"": 150 },
                { ""file_path"": ""/en2.jpg"", ""iso_639_1"": ""en"", ""width"": 100, ""height"": 150 },
                { ""file_path"": ""/ru1.jpg"", ""iso_639_1"": ""ru"", ""width"": 200, ""height"": 300 },
                { ""file_path"": ""/en3.jpg"", ""iso_639_1"": ""en"", ""width"": 100, ""height"": 150 },
                { ""file_path"": ""/ru2.jpg"", ""iso_639_1"": ""ru"", ""width"": 200, ""height"": 300 }
              ]
            }";

            using var doc = JsonDocument.Parse(json);
            var selected = TmdbImageSelector.Select(doc.RootElement, "posters", 2);

            Assert.Equal(new[] { "/ru1.jpg", "/ru2.jpg", "/plain.jpg", "/en1.jpg", "/en2.jpg" }, selected.Select(i => i.Path));
            Assert.Equal("ru", selected[0].Language);
            Assert.Equal(200, selected[0].Width);
        }
    }
}
