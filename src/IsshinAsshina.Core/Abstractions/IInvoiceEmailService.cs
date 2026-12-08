namespace IsshinAsshina.Core.Abstractions;

public interface IInvoiceEmailService
{
    Task SendInvoiceAsync(
        string recipientEmail,
        string invoiceNumber,
        ReadOnlyMemory<byte> invoicePdf,
        ReadOnlyMemory<byte> ticketPdf,
        CancellationToken cancellationToken = default);
}
