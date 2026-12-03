using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace IsshinAsshina.Infrastructure.Invoices;

public sealed class MailKitInvoiceEmailTransport : IInvoiceEmailTransport
{
    public async Task SendAsync(
        SmtpEmailSettings settings,
        string recipientAddress,
        string invoiceNumber,
        ReadOnlyMemory<byte> invoicePdf,
        CancellationToken cancellationToken)
    {
        var sender = InvoiceEmailService.ParseEmailAddress(settings.SenderAddress, nameof(settings.SenderAddress));
        var recipient = InvoiceEmailService.ParseEmailAddress(recipientAddress, nameof(recipientAddress));
        var message = new MimeMessage();
        var senderMailbox = new MailboxAddress(settings.SenderName, sender);
        var recipientMailbox = new MailboxAddress(string.Empty, recipient);
        message.From.Add(senderMailbox);
        message.To.Add(recipientMailbox);
        message.Subject = $"Facture Isshin Asshina {invoiceNumber}";
        message.Body = new BodyBuilder
        {
            TextBody =
                $"Bonjour,\n\nVeuillez trouver en pièce jointe votre facture {invoiceNumber} au format PDF.\n\nIsshin Asshina",
            Attachments =
            {
                new MimePart("application", "pdf")
                {
                    Content = new MimeContent(
                        new MemoryStream(invoicePdf.ToArray(), writable: false),
                        ContentEncoding.Base64),
                    FileName = $"Facture-{invoiceNumber}.pdf",
                    ContentDisposition = new ContentDisposition(ContentDisposition.Attachment)
                }
            }
        }.ToMessageBody();

        using var client = new SmtpClient();
        var secureSocketOptions = settings.Port == 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;
        await client.ConnectAsync(settings.Host, settings.Port, secureSocketOptions, cancellationToken);
        if (!string.IsNullOrWhiteSpace(settings.Username))
        {
            await client.AuthenticateAsync(settings.Username, settings.Password, cancellationToken);
        }

        await client.SendAsync(
            new SmtpSendRequest(message, senderMailbox, [recipientMailbox]),
            cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
