using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IBilletPdfService
{
    Task<byte[]> GeneratePdfAsync(
        TicketPdfRequest request,
        CancellationToken cancellationToken = default);

    Task<string> GenerateAsync(
        TicketPdfRequest request,
        CancellationToken cancellationToken = default);
}
