using System;
using System.Net;
using System.Net.Http;

namespace Jellyfin.Plugin.Kinopoisk
{
    public static class KinopoiskProxyHttp
    {
        public static HttpClientHandler CreateHandler(string proxyUrl, bool allowAutoRedirect)
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = allowAutoRedirect
            };

            if (RemoteUrlGuard.IsAllowedProxyUrl(proxyUrl) &&
                Uri.TryCreate(proxyUrl.Trim(), UriKind.Absolute, out var proxyUri))
            {
                handler.Proxy = new WebProxy(proxyUri);
                handler.UseProxy = true;
            }

            return handler;
        }
    }
}