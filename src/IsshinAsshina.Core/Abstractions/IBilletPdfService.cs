using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IBilletPdfService
{
    Task<string> GenerateAsync(
        TicketPdfRequest request,
        CancellationToken cancellationToken = default);
}
