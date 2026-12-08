using MailKit;
using MimeKit;

namespace IsshinAsshina.Infrastructure.Invoices;

internal static class PdfEmailAttachment
{
    public static MimePart Create(string fileName, ReadOnlyMemory<byte> pdf)
    {
        return new MimePart("application", "pdf")
        {
            Content = new MimeContent(new MemoryStream(pdf.ToArray(), writable: false)),
            ContentTransferEncoding = ContentEncoding.Base64,
            FileName = fileName,
            ContentDisposition = new ContentDisposition(ContentDisposition.Attachment)
        };
    }
}
