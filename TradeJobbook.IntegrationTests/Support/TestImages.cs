using System.Text;

namespace TradeJobbook.IntegrationTests.Support;

/// <summary>Small byte arrays that start with the real file signatures the API checks.</summary>
public static class TestImages
{
    public static byte[] Jpeg(int size = 2048) => WithHeader([0xFF, 0xD8, 0xFF, 0xE0], size);

    public static byte[] Png(int size = 2048) => WithHeader([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], size);

    public static byte[] Heic(int size = 2048) => WithHeader([0x00, 0x00, 0x00, 0x18, .. Encoding.ASCII.GetBytes("ftypheic")], size);

    public static byte[] Gif(int size = 2048) => WithHeader(Encoding.ASCII.GetBytes("GIF89a"), size);

    private static byte[] WithHeader(byte[] header, int size)
    {
        var bytes = new byte[Math.Max(size, header.Length)];
        header.CopyTo(bytes, 0);
        return bytes;
    }
}
