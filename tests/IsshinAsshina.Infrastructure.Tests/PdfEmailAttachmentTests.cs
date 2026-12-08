using IsshinAsshina.Infrastructure.Invoices;
using MimeKit;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class PdfEmailAttachmentTests
{
    [Fact]
    public void Create_SerializesPdfAttachmentsWithoutChangingTheirBytes()
    {
        var invoice = CreatePdfBytes(257);
        var ticket = CreatePdfBytes(193);
        var message = new MimeMessage
        {
            Body = new Multipart("mixed")
            {
                PdfEmailAttachment.Create("invoice.pdf", invoice),
                PdfEmailAttachment.Create("ticket.pdf", ticket)
            }
        };

        using var serialized = new MemoryStream();
        message.WriteTo(serialized);
        serialized.Position = 0;
        var parsed = MimeMessage.Load(serialized);

        var attachments = parsed.Attachments.Cast<MimePart>().ToArray();
        Assert.Equal(2, attachments.Length);
        Assert.Equal("invoice.pdf", attachments[0].FileName);
        Assert.Equal("ticket.pdf", attachments[1].FileName);
        Assert.Equal(invoice, Decode(attachments[0]));
        Assert.Equal(ticket, Decode(attachments[1]));
    }

    private static byte[] CreatePdfBytes(int length)
    {
        var bytes = new byte[length];
        "%PDF-1.7\n"u8.CopyTo(bytes);
        Random.Shared.NextBytes(bytes.AsSpan(9));
        return bytes;
    }

    private static byte[] Decode(MimePart part)
    {
        using var stream = new MemoryStream();
        var content = part.Content ?? throw new InvalidOperationException("The MIME attachment has no content.");
        content.DecodeTo(stream);
        return stream.ToArray();
    }
}
