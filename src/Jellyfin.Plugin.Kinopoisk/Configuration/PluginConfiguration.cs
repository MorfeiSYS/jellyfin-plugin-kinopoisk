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

        public bool ProxyKinopoisk { get; set; } = true;

        public bool ProxyTmdb { get; set; } = true;

        public bool ProxyFanArt { get; set; } = true;

        public bool ProxyITunes { get; set; } = true;

        public bool ProxyMovieMania { get; set; } = true;

        public bool DownloadPrimaryImages { get; set; } = true;

        public bool DownloadBackdropImages { get; set; } = true;

        public bool DownloadThumbImages { get; set; } = true;

        public bool DownloadBannerImages { get; set; } = true;

        public bool UseTmdbImages { get; set; } = true;

        public bool UseFanArtImages { get; set; } = true;

        public bool UseITunesImages { get; set; } = true;

        public bool UseMovieManiaImages { get; set; } = false;

        public string TmdbApiToken { get; set; } = "190bcf1a7c7cbbf8074ad962ec8c8776";

        public string FanArtApiToken { get; set; } = "060835d7ce393492157f135cfc25c050";
    }
}
