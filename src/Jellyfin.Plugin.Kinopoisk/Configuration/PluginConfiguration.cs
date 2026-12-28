using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Kinopoisk.Configuration
{
    public class PluginConfiguration : BasePluginConfiguration
    {
        // https://kinopoiskapiunofficial.tech/
        public string ApiToken { get; set; } = "85d30ae5-d875-4c5f-900d-8e37bb20625e";

        /// <summary>
        /// Colored marker before N+ in OfficialRating (plain text; CustomRating stays plain N+).
        /// </summary>
        public bool ColorizeAgeRating { get; set; } = true;

        /// <summary>
        /// HTTP(S) proxy URL for Kinopoisk API and images, e.g. http://127.0.0.1:8080. Other schemes are ignored.
        /// </summary>
        public string ProxyUrl { get; set; } = string.Empty;

        public bool DownloadPrimaryImages { get; set; } = true;

        public bool DownloadBackdropImages { get; set; } = true;

        public bool DownloadThumbImages { get; set; } = true;

        public bool DownloadBannerImages { get; set; } = true;
    }
}
