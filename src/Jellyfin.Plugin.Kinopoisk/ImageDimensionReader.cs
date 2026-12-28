using System;

namespace Jellyfin.Plugin.Kinopoisk
{
    public static class ImageDimensionReader
    {
        public static bool TryRead(ReadOnlySpan<byte> data, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (data.Length < 10)
                return false;

            if (TryReadPng(data, out width, out height))
                return true;
            if (TryReadGif(data, out width, out height))
                return true;
            if (TryReadWebp(data, out width, out height))
                return true;
            if (TryReadJpeg(data, out width, out height))
                return true;

            return false;
        }

        private static bool TryReadPng(ReadOnlySpan<byte> data, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (data.Length < 24)
                return false;
            if (data[0] != 0x89 || data[1] != 0x50 || data[2] != 0x4E || data[3] != 0x47)
                return false;

            width = ReadInt32BigEndian(data.Slice(16, 4));
            height = ReadInt32BigEndian(data.Slice(20, 4));
            return width > 0 && height > 0;
        }

        private static bool TryReadGif(ReadOnlySpan<byte> data, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (data.Length < 10)
                return false;
            if (data[0] != (byte)'G' || data[1] != (byte)'I' || data[2] != (byte)'F')
                return false;

            width = data[6] | (data[7] << 8);
            height = data[8] | (data[9] << 8);
            return width > 0 && height > 0;
        }

        private static bool TryReadWebp(ReadOnlySpan<byte> data, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (data.Length < 30)
                return false;
            if (data[0] != (byte)'R' || data[1] != (byte)'I' || data[2] != (byte)'F' || data[3] != (byte)'F')
                return false;
            if (data[8] != (byte)'W' || data[9] != (byte)'E' || data[10] != (byte)'B' || data[11] != (byte)'P')
                return false;

            if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)'X')
            {
                width = 1 + (data[24] | (data[25] << 8) | (data[26] << 16));
                height = 1 + (data[27] | (data[28] << 8) | (data[29] << 16));
                return width > 1 && height > 1;
            }

            if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)'L')
            {
                if (data.Length < 25 || data[20] != 0x2F)
                    return false;
                var bits = data[21] | (data[22] << 8) | (data[23] << 16) | (data[24] << 24);
                width = (bits & 0x3FFF) + 1;
                height = ((bits >> 14) & 0x3FFF) + 1;
                return width > 0 && height > 0;
            }

            if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)' ')
            {
                if (data.Length < 30)
                    return false;
                width = (data[26] | (data[27] << 8)) & 0x3FFF;
                height = (data[28] | (data[29] << 8)) & 0x3FFF;
                return width > 0 && height > 0;
            }

            return false;
        }

        private static bool TryReadJpeg(ReadOnlySpan<byte> data, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8)
                return false;

            var i = 2;
            while (i + 8 < data.Length)
            {
                if (data[i] != 0xFF)
                {
                    i++;
                    continue;
                }

                while (i < data.Length && data[i] == 0xFF)
                    i++;
                if (i >= data.Length)
                    return false;

                var marker = data[i++];
                if (marker == 0xD8 || marker == 0xD9 || (marker >= 0xD0 && marker <= 0xD7))
                    continue;
                if (i + 1 >= data.Length)
                    return false;

                var segmentLength = (data[i] << 8) | data[i + 1];
                if (segmentLength < 2)
                    return false;

                var isSof = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (isSof)
                {
                    if (i + 6 >= data.Length)
                        return false;
                    height = (data[i + 3] << 8) | data[i + 4];
                    width = (data[i + 5] << 8) | data[i + 6];
                    return width > 0 && height > 0;
                }

                i += segmentLength;
            }

            return false;
        }

        private static int ReadInt32BigEndian(ReadOnlySpan<byte> data)
            => (data[0] << 24) | (data[1] << 16) | (data[2] << 8) | data[3];
    }
}
