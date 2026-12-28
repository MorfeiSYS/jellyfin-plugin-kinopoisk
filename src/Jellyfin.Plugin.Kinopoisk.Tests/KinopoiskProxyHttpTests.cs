using System;
using System.Net;
using Xunit;

namespace Jellyfin.Plugin.Kinopoisk.Tests
{
    public class KinopoiskProxyHttpTests
    {
        [Fact]
        public void CreateHandler_SetsProxyWhenUrlProvided()
        {
            var handler = KinopoiskProxyHttp.CreateHandler("http://127.0.0.1:3128", allowAutoRedirect: true);

            Assert.True(handler.UseProxy);
            Assert.Equal(new Uri("http://127.0.0.1:3128/"), handler.Proxy.GetProxy(new Uri("https://kinopoiskapiunofficial.tech/")));
        }

        [Fact]
        public void CreateHandler_NoProxyWhenUrlEmpty()
        {
            var handler = KinopoiskProxyHttp.CreateHandler(string.Empty, allowAutoRedirect: false);

            Assert.Null(handler.Proxy);
            Assert.False(handler.AllowAutoRedirect);
        }
    }
}