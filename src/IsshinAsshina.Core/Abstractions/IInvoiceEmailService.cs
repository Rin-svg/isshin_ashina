namespace IsshinAsshina.Core.Abstractions;

public interface IInvoiceEmailService
{
    Task SendInvoiceAsync(
        string recipientEmail,
        string invoiceNumber,
        ReadOnlyMemory<byte> invoicePdf,
        CancellationToken cancellationToken = default);
}
