using IsshinAsshina.App;
using QRCoder;

namespace IsshinAsshina.App.Tests;

public sealed class TicketQrCodeDecoderTests
{
    [Fact]
    public void Decode_ReturnsTheSignedTicketPayloadFromGeneratedQrImage()
    {
        const string expected = "ISS1|reservation|ticket-number|seat|departure|signature";
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(expected, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(8);

        var decoded = TicketQrCodeDecoder.Decode(TicketQrCodeDecoder.CreateReader(), png);

        Assert.Equal(expected, decoded);
    }
}
