using IsshinAsshina.Infrastructure.Invoices;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace IsshinAsshina.Infrastructure.Reports;

public sealed class MailKitDailyAiReportEmailTransport : IDailyAiReportEmailTransport
{
    public async Task SendAsync(
        SmtpEmailSettings settings,
        IReadOnlyList<string> recipients,
        DateOnly reportDate,
        ReadOnlyMemory<byte> pdf,
        CancellationToken cancellationToken = default)
    {
        if (recipients.Count == 0)
        {
            throw new ArgumentException("Au moins un destinataire est requis.", nameof(recipients));
        }

        var sender = InvoiceEmailService.ParseEmailAddress(settings.SenderAddress, nameof(settings.SenderAddress));
        var senderMailbox = new MailboxAddress(settings.SenderName, sender);
        var message = new MimeMessage();
        message.From.Add(senderMailbox);
        message.To.Add(new MailboxAddress(string.Empty, recipients[0]));
        foreach (var address in recipients.Skip(1))
        {
            message.Bcc.Add(new MailboxAddress(string.Empty, address));
        }

        message.Subject = $"Rapport quotidien Isshin Asshina — {reportDate:dd/MM/yyyy}";
        message.Body = new BodyBuilder
        {
            TextBody =
                $"Bonjour,\n\nVeuillez trouver en pièce jointe le rapport quotidien de l'agence pour le {reportDate:dd/MM/yyyy}.\n\nIsshin Asshina",
            HtmlBody =
                $"<p>Bonjour,</p><p>Veuillez trouver en pièce jointe le rapport quotidien de l'agence pour le <strong>{reportDate:dd/MM/yyyy}</strong>.</p><p>Isshin Asshina</p>",
            Attachments =
            {
                new MimePart("application", "pdf")
                {
                    Content = new MimeContent(
                        new MemoryStream(pdf.ToArray(), writable: false),
                        ContentEncoding.Base64),
                    FileName = $"rapport-ia-{reportDate:yyyy-MM-dd}.pdf",
                    ContentDisposition = new ContentDisposition(ContentDisposition.Attachment)
                }
            }
        }.ToMessageBody();

        using var client = new SmtpClient();
        var secureSocketOptions = settings.Port == 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;
        await client.ConnectAsync(settings.Host, settings.Port, secureSocketOptions, cancellationToken);
        await SmtpAuthentication.AuthenticateAsync(client, settings, cancellationToken);

        await client.SendAsync(
            new SmtpSendRequest(message, senderMailbox, recipients.Select(address =>
                new MailboxAddress(string.Empty, address)).ToArray()),
            cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
