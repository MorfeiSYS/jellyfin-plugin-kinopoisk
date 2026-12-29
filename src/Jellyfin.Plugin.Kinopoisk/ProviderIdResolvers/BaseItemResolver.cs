using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Kinopoisk.ProviderIdResolvers
{
    public class BaseItemResolver : IProviderIdResolver<BaseItem>
    {
        private readonly Regex _kinopoiskIdRegex = new(@"kp-?(?<kinopoiskId>\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private readonly ILogger<BaseItemResolver> _logger;

        public BaseItemResolver(ILogger<BaseItemResolver> logger)
        {
            _logger = logger;
        }

        public Task<(bool IsSuccess, int ProviderId)> TryResolve(BaseItem info, CancellationToken? ct = null)
        {
            if (info != null && info.TryGetProviderId(Constants.ProviderId, out var idStr) && int.TryParse(idStr, out var stored) && stored > 0)
            {
                _logger.LogDebug("Got KinopoiskProviderId from metadata ({Id})", stored);
                return Task.FromResult((true, stored));
            }

            if (!string.IsNullOrEmpty(info?.Path))
            {
                var match = _kinopoiskIdRegex.Match(info.Path);
                if (match.Success && int.TryParse(match.Groups["kinopoiskId"].Value, out var fromPath) && fromPath > 0)
                {
                    _logger.LogDebug("Got KinopoiskProviderId from filename ({Id}, {Path})", fromPath, info.Path);
                    return Task.FromResult((true, fromPath));
                }
            }

            return Task.FromResult((false, 0));
        }
    }
}
