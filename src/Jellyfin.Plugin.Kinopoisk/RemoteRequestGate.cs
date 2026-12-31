using System.Threading;

namespace Jellyfin.Plugin.Kinopoisk
{
    internal static class RemoteRequestGate
    {
        public static readonly SemaphoreSlim ImageProbes = new(6);
    }
}
