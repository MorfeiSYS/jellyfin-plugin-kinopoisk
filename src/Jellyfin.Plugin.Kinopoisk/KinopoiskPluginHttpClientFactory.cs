using System.Net.Http;
using Jellyfin.Plugin.Kinopoisk.Configuration;
using KinopoiskUnofficialInfo.ApiClient;

namespace Jellyfin.Plugin.Kinopoisk
{
    public class KinopoiskPluginHttpClientFactory : IKinopoiskHttpClientFactory
    {
        public HttpClient CreateKinopoiskApiClient(bool allowAutoRedirect = false)
        {
            var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
            var handler = KinopoiskProxyHttp.CreateHandler(config.ProxyUrl, allowAutoRedirect);
            var client = new HttpClient(handler, disposeHandler: true);

            if (!string.IsNullOrEmpty(config.ApiToken))
            {
                client.DefaultRequestHeaders.TryAddWithoutValidation("X-API-KEY", config.ApiToken);
            }

            return client;
        }
    }
}