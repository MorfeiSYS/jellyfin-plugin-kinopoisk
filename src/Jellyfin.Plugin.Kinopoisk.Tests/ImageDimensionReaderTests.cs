using System;
using Xunit;

namespace Jellyfin.Plugin.Kinopoisk.Tests
{
    public class ImageDimensionReaderTests
    {
        [Fact]
        public void TryReadPngDimensions()
        {
            var png = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

            Assert.True(ImageDimensionReader.TryRead(png, out var width, out var height));
            Assert.Equal(1, width);
            Assert.Equal(1, height);
        }

        [Fact]
        public void TryReadGifDimensions()
        {
            var gif = new byte[]
            {
                (byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a',
                0x20, 0x00, 0x10, 0x00
            };

            Assert.True(ImageDimensionReader.TryRead(gif, out var width, out var height));
            Assert.Equal(32, width);
            Assert.Equal(16, height);
        }

        [Fact]
        public void TryReadJpegDimensions()
        {
            var jpeg = new byte[]
            {
                0xFF, 0xD8,
                0xFF, 0xC0, 0x00, 0x0B, 0x08,
                0x01, 0xE0,
                0x03, 0x20,
                0x01, 0x01, 0x11, 0x00
            };

            Assert.True(ImageDimensionReader.TryRead(jpeg, out var width, out var height));
            Assert.Equal(800, width);
            Assert.Equal(480, height);
        }

        [Fact]
        public void ImageSelectionHonorsConfiguration()
        {
            var config = new Configuration.PluginConfiguration
            {
                DownloadPrimaryImages = true,
                DownloadBackdropImages = true,
                DownloadThumbImages = false,
                DownloadBannerImages = false
            };

            var types = KinopoiskImageSelection.GetEnabledTypes(config);

            Assert.Equal(2, types.Count);
            Assert.Contains(MediaBrowser.Model.Entities.ImageType.Primary, types);
            Assert.Contains(MediaBrowser.Model.Entities.ImageType.Backdrop, types);
            Assert.False(KinopoiskImageSelection.IsEnabled(MediaBrowser.Model.Entities.ImageType.Thumb, config));
        }
    }
}
