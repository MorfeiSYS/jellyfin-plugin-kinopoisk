using System;
using System.Net.Http;
using Jellyfin.Plugin.Kinopoisk.Configuration;
using KinopoiskUnofficialInfo.ApiClient;

namespace Jellyfin.Plugin.Kinopoisk
{
    public class KinopoiskPluginHttpClientFactory : IKinopoiskHttpClientFactory
    {
        private readonly HttpClientHandler _handler = KinopoiskProxyHttp.CreateHandler(allowAutoRedirect: false);
        private readonly HttpClientHandler _redirectHandler = KinopoiskProxyHttp.CreateHandler(allowAutoRedirect: true);

        public HttpClient CreateKinopoiskApiClient(bool allowAutoRedirect = false)
        {
            var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
            var client = new HttpClient(allowAutoRedirect ? _redirectHandler : _handler, disposeHandler: false)
            {
                Timeout = TimeSpan.FromSeconds(30)
            };

            if (!string.IsNullOrEmpty(config.ApiToken))
            {
                client.DefaultRequestHeaders.TryAddWithoutValidation("X-API-KEY", config.ApiToken);
            }

            return client;
        }
    }
}
