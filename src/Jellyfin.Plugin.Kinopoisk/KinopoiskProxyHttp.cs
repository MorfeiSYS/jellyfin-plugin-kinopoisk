using System;
using System.Net;
using System.Net.Http;
using Jellyfin.Plugin.Kinopoisk.Configuration;

namespace Jellyfin.Plugin.Kinopoisk
{
    public static class KinopoiskProxyHttp
    {
        public static HttpClientHandler CreateHandler(bool allowAutoRedirect)
            => CreateHandler(null, allowAutoRedirect, useResourceFlags: true);

        public static HttpClientHandler CreateHandler(string proxyUrl, bool allowAutoRedirect)
            => CreateHandler(proxyUrl, allowAutoRedirect, useResourceFlags: false);

        private static HttpClientHandler CreateHandler(string proxyUrl, bool allowAutoRedirect, bool useResourceFlags)
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = allowAutoRedirect,
                MaxConnectionsPerServer = 8
            };

            if (useResourceFlags)
            {
                handler.Proxy = new ResourceAwareWebProxy();
                handler.UseProxy = true;
                return handler;
            }

            if (RemoteUrlGuard.IsAllowedProxyUrl(proxyUrl) &&
                Uri.TryCreate(proxyUrl.Trim(), UriKind.Absolute, out var proxyUri))
            {
                handler.Proxy = new WebProxy(proxyUri);
                handler.UseProxy = true;
            }

            return handler;
        }

        internal static bool IsProxyEnabledForHost(string host, PluginConfiguration config)
        {
            config ??= new PluginConfiguration();
            if (HostMatches(host, "tmdb.org") || HostMatches(host, "themoviedb.org"))
                return config.ProxyTmdb;
            if (HostMatches(host, "fanart.tv"))
                return config.ProxyFanArt;
            if (HostMatches(host, "itunes.apple.com") || HostMatches(host, "mzstatic.com"))
                return config.ProxyITunes;
            if (HostMatches(host, "moviemania.io"))
                return config.ProxyMovieMania;
            return config.ProxyKinopoisk;
        }

        private static bool HostMatches(string host, string suffix)
        {
            if (string.IsNullOrWhiteSpace(host))
                return false;
            host = host.Trim().TrimEnd('.').ToLowerInvariant();
            return host == suffix || host.EndsWith("." + suffix, StringComparison.Ordinal);
        }

        private sealed class ResourceAwareWebProxy : IWebProxy
        {
            public ICredentials Credentials { get; set; }

            public Uri GetProxy(Uri destination)
            {
                if (destination is null || IsBypassed(destination))
                    return destination;

                var proxyUrl = Plugin.Instance?.Configuration?.ProxyUrl;
                return Uri.TryCreate(proxyUrl?.Trim(), UriKind.Absolute, out var proxyUri)
                    ? proxyUri
                    : destination;
            }

            public bool IsBypassed(Uri host)
            {
                var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
                if (!RemoteUrlGuard.IsAllowedProxyUrl(config.ProxyUrl))
                    return true;
                return host is null || !IsProxyEnabledForHost(host.Host, config);
            }
        }
    }
}
