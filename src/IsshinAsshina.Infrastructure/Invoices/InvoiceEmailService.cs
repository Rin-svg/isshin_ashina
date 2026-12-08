using System.Net.Mail;
using System.Text.RegularExpressions;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Infrastructure.Invoices;

public sealed partial class InvoiceEmailService(
    SmtpEmailSettings settings,
    IInvoiceEmailTransport transport,
    IAuthorizationService authorization) : IInvoiceEmailService
{
    private const int MaximumInvoiceBytes = 10 * 1024 * 1024;
    private static readonly Regex InvoiceNumberPattern = InvoiceNumberRegex();

    public async Task SendInvoiceAsync(
        string recipientEmail,
        string invoiceNumber,
        ReadOnlyMemory<byte> invoicePdf,
        ReadOnlyMemory<byte> ticketPdf,
        CancellationToken cancellationToken = default)
    {
        authorization.RequireRole(UserRole.Administrator, UserRole.Cashier);
        ArgumentException.ThrowIfNullOrWhiteSpace(invoiceNumber);
        if (invoiceNumber.Length > 80 || !InvoiceNumberPattern.IsMatch(invoiceNumber))
        {
            throw new ArgumentException("Le numéro de facture n'est pas valide.", nameof(invoiceNumber));
        }

        var recipient = ParseEmailAddress(recipientEmail, nameof(recipientEmail));
        if (invoicePdf.Length is < 5 or > MaximumInvoiceBytes
            || !invoicePdf.Span[..5].SequenceEqual("%PDF-"u8))
        {
            throw new ArgumentException("La pièce jointe doit être une facture PDF valide de moins de 10 Mio.", nameof(invoicePdf));
        }

        if (ticketPdf.Length is < 5 or > MaximumInvoiceBytes
            || !ticketPdf.Span[..5].SequenceEqual("%PDF-"u8))
        {
            throw new ArgumentException("La pièce jointe doit être un billet PDF valide de moins de 10 Mio.", nameof(ticketPdf));
        }

        settings.Validate();
        await transport.SendAsync(settings, recipient, invoiceNumber, invoicePdf, ticketPdf, cancellationToken);
    }

    internal static string ParseEmailAddress(string? value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        var normalized = value.Trim();
        if (normalized.Length > 254
            || normalized.Contains('\r')
            || normalized.Contains('\n')
            || !MailAddress.TryCreate(normalized, out var address)
            || !string.Equals(address.Address, normalized, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Saisissez une adresse courriel valide.", parameterName);
        }

        return address.Address;
    }

    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9-]{0,79}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InvoiceNumberRegex();
}
