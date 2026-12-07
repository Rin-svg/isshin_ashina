using System.Drawing;
using System.IO;
using ZXing;
using ZXing.Common;
using ZXing.Windows.Compatibility;

namespace IsshinAsshina.App;

internal static class TicketQrCodeDecoder
{
    public static BarcodeReader CreateReader() =>
        new()
        {
            AutoRotate = true,
            Options = new DecodingOptions
            {
                TryHarder = true,
                PossibleFormats = [BarcodeFormat.QR_CODE]
            }
        };

    public static string? Decode(BarcodeReader reader, byte[] encodedImage)
    {
        using var stream = new MemoryStream(encodedImage, writable: false);
        using var bitmap = new Bitmap(stream);
        return reader.Decode(bitmap)?.Text;
    }
}
