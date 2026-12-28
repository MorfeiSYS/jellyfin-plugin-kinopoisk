using System.Collections.Generic;
using Newtonsoft.Json;

namespace KinopoiskUnofficialInfo.ApiClient
{
    public class FilmImagesResponse
    {
        [JsonProperty("total")]
        public int Total { get; set; }

        [JsonProperty("totalPages")]
        public int TotalPages { get; set; }

        [JsonProperty("items")]
        public IList<FilmImageItem> Items { get; set; } = new List<FilmImageItem>();
    }

    public class FilmImageItem
    {
        [JsonProperty("imageUrl")]
        public string ImageUrl { get; set; }

        [JsonProperty("previewUrl")]
        public string PreviewUrl { get; set; }
    }
}
