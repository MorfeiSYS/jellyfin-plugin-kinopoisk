using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Jellyfin.Plugin.Kinopoisk.Tests")]

namespace Jellyfin.Plugin.Kinopoisk
{
    public static class RemoteUrlGuard
    {
        internal static Func<Uri, CancellationToken, Task<bool>> RemoteTargetChecker { get; set; }

        private static readonly string[] AllowedHostSuffixes =
        {
            "kinopoiskapiunofficial.tech",
            "kinopoisk.ru",
            "mds.yandex.net",
            "kp.yandex.net",
            "tmdb.org",
            "fanart.tv",
            "mzstatic.com",
            "moviemania.io"
        };

        private static readonly string[] AllowedApiHostSuffixes =
        {
            "kinopoiskapiunofficial.tech",
            "themoviedb.org",
            "fanart.tv",
            "itunes.apple.com",
            "moviemania.io"
        };

        public static bool TryNormalizeImageUrl(string url, out string normalized)
        {
            normalized = null;
            if (!TryCreateHttpUri(url, out var uri))
                return false;

            if (!IsAllowedHost(uri.Host))
                return false;

            normalized = uri.AbsoluteUri;
            return true;
        }

        public static bool IsAllowedImageUrl(string url)
            => TryNormalizeImageUrl(url, out _);

        public static bool TryCreateHttpUri(string url, out Uri uri)
        {
            uri = null;
            if (string.IsNullOrWhiteSpace(url))
                return false;

            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
                return false;

            if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                return false;

            if (!string.IsNullOrEmpty(uri.UserInfo))
                return false;

            if (uri.IsLoopback || IsIpLiteralBlocked(uri))
                return false;

            if (uri.Scheme == Uri.UriSchemeHttp)
            {
                var builder = new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 };
                uri = builder.Uri;
            }

            return true;
        }

        public static bool IsAllowedHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host))
                return false;

            host = host.Trim().TrimEnd('.').ToLowerInvariant();
            foreach (var suffix in AllowedHostSuffixes)
            {
                if (host == suffix || host.EndsWith("." + suffix, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        public static async Task<bool> IsSafeRemoteTarget(Uri uri, CancellationToken cancellationToken)
        {
            if (uri is null || !IsAllowedHost(uri.Host) || uri.IsLoopback || IsIpLiteralBlocked(uri))
                return false;

            if (RemoteTargetChecker != null)
                return await RemoteTargetChecker(uri, cancellationToken).ConfigureAwait(false);

            IPAddress[] addresses;
            try
            {
                addresses = await Dns.GetHostAddressesAsync(uri.DnsSafeHost, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception)
            {
                return false;
            }

            if (addresses is null || addresses.Length == 0)
                return false;

            foreach (var address in addresses)
            {
                if (IsBlockedAddress(address))
                    return false;
            }

            return true;
        }

        public static bool TryNormalizeApiUrl(string url, out string normalized)
        {
            normalized = null;
            if (!TryCreateHttpUri(url, out var uri))
                return false;

            if (!IsAllowedApiHost(uri.Host))
                return false;

            normalized = uri.AbsoluteUri;
            return true;
        }

        public static bool IsAllowedApiHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host))
                return false;

            host = host.Trim().TrimEnd('.').ToLowerInvariant();
            foreach (var suffix in AllowedApiHostSuffixes)
            {
                if (host == suffix || host.EndsWith("." + suffix, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        public static bool IsAllowedProxyUrl(string proxyUrl)
        {
            if (string.IsNullOrWhiteSpace(proxyUrl))
                return false;

            if (!Uri.TryCreate(proxyUrl.Trim(), UriKind.Absolute, out var uri))
                return false;

            return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
        }

        private static bool IsIpLiteralBlocked(Uri uri)
        {
            if (uri.HostNameType != UriHostNameType.IPv4 && uri.HostNameType != UriHostNameType.IPv6)
                return false;

            return IPAddress.TryParse(uri.IdnHost.Trim('[', ']'), out var address) && IsBlockedAddress(address);
        }

        internal static bool IsBlockedAddress(IPAddress address)
        {
            if (address is null)
                return true;

            if (address.IsIPv4MappedToIPv6)
                address = address.MapToIPv4();

            if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
                return true;

            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                var bytes = address.GetAddressBytes();
                if (bytes[0] == 0 || bytes[0] == 10 || bytes[0] == 127)
                    return true;
                if (bytes[0] == 169 && bytes[1] == 254)
                    return true;
                if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                    return true;
                if (bytes[0] == 192 && bytes[1] == 168)
                    return true;
                if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127)
                    return true;
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal)
                    return true;
            }

            return false;
        }
    }
}
