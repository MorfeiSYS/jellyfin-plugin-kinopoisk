using Jellyfin.Plugin.Kinopoisk.ProviderIdResolvers;
using KinopoiskUnofficialInfo.ApiClient;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Providers;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Kinopoisk
{
    /// <summary>
    /// Registers services
    /// </summary>
    public class KinopoiskPluginServiceRegistrator : IPluginServiceRegistrator
    {
        public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
        {
            serviceCollection.AddSingleton<IKinopoiskHttpClientFactory, KinopoiskPluginHttpClientFactory>();
            serviceCollection.AddHostedService<LegacyHtmlAgeRatingCleanup>();

            serviceCollection.AddHttpClient(Constants.HttpClientMetadata)
                .ConfigureHttpClient(c => c.Timeout = System.TimeSpan.FromSeconds(30))
                .ConfigurePrimaryHttpMessageHandler(_ => KinopoiskProxyHttp.CreateHandler(allowAutoRedirect: false));

            serviceCollection.AddHttpClient(Constants.HttpClientImageProbe)
                .ConfigureHttpClient(c => c.Timeout = System.TimeSpan.FromSeconds(30))
                .ConfigurePrimaryHttpMessageHandler(_ => KinopoiskProxyHttp.CreateHandler(allowAutoRedirect: false));

            serviceCollection.AddHttpClient(Constants.HttpClientExtra)
                .ConfigureHttpClient(c => c.Timeout = System.TimeSpan.FromSeconds(30))
                .ConfigurePrimaryHttpMessageHandler(_ => KinopoiskProxyHttp.CreateHandler(allowAutoRedirect: false));

            serviceCollection.AddSingleton<ExtraImageSources>();

            serviceCollection.AddSingleton<KinopoiskApiClient>();
            serviceCollection.AddSingleton<IKinopoiskApiClient>((sp) => new CachedKinopoiskApiClient(
                sp.GetRequiredService<KinopoiskApiClient>(),
                sp.GetRequiredService<IMemoryCache>(),
                sp.GetRequiredService<ILogger<CachedKinopoiskApiClient>>()
            ));

            serviceCollection.AddSingleton<IProviderIdResolver<MovieInfo>, VideoResolver<MovieInfo>>();
            serviceCollection.AddSingleton<IProviderIdResolver<SeriesInfo>, VideoResolver<SeriesInfo>>();
            serviceCollection.AddSingleton<IProviderIdResolver<PersonLookupInfo>, CommonResolver<PersonLookupInfo>>();
            serviceCollection.AddSingleton<IProviderIdResolver<BaseItem>, BaseItemResolver>();
            serviceCollection.AddSingleton<IProviderIdResolver<EpisodeInfo>, EpisodeResolver>();
        }
    }
}