using System;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Kinopoisk
{
    /// <summary>
    /// Rewrites leftover HTML OfficialRating values after plugin upgrade.
    /// </summary>
    public sealed class LegacyHtmlAgeRatingCleanup : IHostedService, IDisposable
    {
        private readonly ILibraryManager _libraryManager;
        private readonly IHostApplicationLifetime _appLifetime;
        private readonly ILogger<LegacyHtmlAgeRatingCleanup> _logger;
        private int _started;

        public LegacyHtmlAgeRatingCleanup(
            ILibraryManager libraryManager,
            IHostApplicationLifetime appLifetime,
            ILogger<LegacyHtmlAgeRatingCleanup> logger)
        {
            _libraryManager = libraryManager ?? throw new ArgumentNullException(nameof(libraryManager));
            _appLifetime = appLifetime ?? throw new ArgumentNullException(nameof(appLifetime));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _libraryManager.ItemAdded += OnItemChanged;
            _appLifetime.ApplicationStarted.Register(() =>
            {
                _ = Task.Run(() => SanitizeLibraryAsync(CancellationToken.None));
            });
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            Dispose();
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            _libraryManager.ItemAdded -= OnItemChanged;
        }

        private void OnItemChanged(object sender, ItemChangeEventArgs e)
        {
            if (e?.Item is null || !KinopoiskAgeRating.IsLegacyHtmlOfficialRating(e.Item.OfficialRating))
                return;

            _ = Task.Run(() => SanitizeItemAsync(e.Item, CancellationToken.None));
        }

        private async Task SanitizeLibraryAsync(CancellationToken cancellationToken)
        {
            if (Interlocked.Exchange(ref _started, 1) == 1)
                return;

            try
            {
                var items = _libraryManager.GetItemList(new InternalItemsQuery
                {
                    IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Series },
                    Recursive = true
                });

                var colorize = Plugin.Instance?.Configuration?.ColorizeAgeRating ?? true;
                var updated = 0;
                foreach (var item in items)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!KinopoiskAgeRating.IsLegacyHtmlOfficialRating(item.OfficialRating))
                        continue;

                    KinopoiskAgeRating.SanitizeLegacyOfficialRating(item, colorize);
                    await _libraryManager.UpdateItemAsync(
                        item,
                        item.GetParent(),
                        ItemUpdateType.MetadataEdit,
                        cancellationToken).ConfigureAwait(false);
                    updated++;
                }

                if (updated > 0)
                    _logger.LogInformation("Rewrote HTML age ratings on {Count} items", updated);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to rewrite leftover HTML age ratings");
            }
        }

        private async Task SanitizeItemAsync(BaseItem item, CancellationToken cancellationToken)
        {
            try
            {
                var colorize = Plugin.Instance?.Configuration?.ColorizeAgeRating ?? true;
                KinopoiskAgeRating.SanitizeLegacyOfficialRating(item, colorize);
                await _libraryManager.UpdateItemAsync(
                    item,
                    item.GetParent(),
                    ItemUpdateType.MetadataEdit,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Failed to rewrite HTML age rating for {Name}", item?.Name);
            }
        }
    }
}
