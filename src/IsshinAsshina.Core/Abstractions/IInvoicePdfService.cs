using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IInvoicePdfService
{
    Task<byte[]> GenerateAsync(
        InvoicePdfRequest request,
        CancellationToken cancellationToken = default);
}
