using System.Collections.Generic;
using Jellyfin.Plugin.Kinopoisk.Configuration;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.Kinopoisk
{
    public static class KinopoiskImageSelection
    {
        public static IReadOnlyList<ImageType> GetEnabledTypes(PluginConfiguration configuration = null)
        {
            var config = configuration ?? Plugin.Instance?.Configuration ?? new PluginConfiguration();
            var types = new List<ImageType>(4);
            if (config.DownloadPrimaryImages)
                types.Add(ImageType.Primary);
            if (config.DownloadBackdropImages)
                types.Add(ImageType.Backdrop);
            if (config.DownloadThumbImages)
                types.Add(ImageType.Thumb);
            if (config.DownloadBannerImages)
                types.Add(ImageType.Banner);
            return types;
        }

        public static bool IsEnabled(ImageType type, PluginConfiguration configuration = null)
        {
            foreach (var enabled in GetEnabledTypes(configuration))
            {
                if (enabled == type)
                    return true;
            }

            return false;
        }
    }
}
