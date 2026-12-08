namespace IsshinAsshina.Infrastructure.Invoices;

public interface IInvoiceEmailTransport
{
    Task SendAsync(
        SmtpEmailSettings settings,
        string recipientAddress,
        string invoiceNumber,
        ReadOnlyMemory<byte> invoicePdf,
        ReadOnlyMemory<byte> ticketPdf,
        CancellationToken cancellationToken);
}
