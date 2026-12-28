using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Kinopoisk.ProviderIdResolvers
{
    public class EpisodeResolver : IProviderIdResolver<EpisodeInfo>
    {
        private readonly ILogger<EpisodeResolver> _logger;

        public EpisodeResolver(ILogger<EpisodeResolver> logger)
        {
            _logger = logger ?? throw new System.ArgumentNullException(nameof(logger));
        }

        public Task<(bool IsSuccess, int ProviderId)> TryResolve(EpisodeInfo info, CancellationToken? ct = null)
        {
            if (info?.SeriesProviderIds != null
                && info.SeriesProviderIds.TryGetValue(Constants.ProviderId, out var idStr)
                && int.TryParse(idStr, out var seriesId))
            {
                _logger.LogDebug("Got series KinopoiskProviderId from episode lookup ({Id})", seriesId);
                return Task.FromResult((true, seriesId));
            }

            return Task.FromResult((false, 0));
        }
    }
}
