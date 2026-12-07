namespace IsshinAsshina.Core.Abstractions;

public interface IInvoiceDeliveryService
{
    Task<string> SendInvoiceAsync(
        Guid reservationId,
        Guid departureId,
        string recipientEmail,
        CancellationToken cancellationToken = default);
}
