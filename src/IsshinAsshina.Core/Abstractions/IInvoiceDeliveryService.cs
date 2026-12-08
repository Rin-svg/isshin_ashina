using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IInvoiceDeliveryService
{
    Task<InvoiceDeliveryResult> SendInvoiceAsync(
        Guid reservationId,
        Guid departureId,
        string recipientEmail,
        CancellationToken cancellationToken = default);
}
