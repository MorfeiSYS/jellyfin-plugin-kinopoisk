using System.Net.Http;

namespace KinopoiskUnofficialInfo.ApiClient
{
    public interface IKinopoiskHttpClientFactory
    {
        HttpClient CreateKinopoiskApiClient(bool allowAutoRedirect = false);
    }
}