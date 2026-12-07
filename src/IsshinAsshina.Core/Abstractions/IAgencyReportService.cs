namespace IsshinAsshina.Core.Abstractions;

public interface IAgencyReportService
{
    Task<string> GenerateAsync(
        int periodDays,
        Guid? routeId = null,
        CancellationToken cancellationToken = default);

    Task<string> GenerateSalesCsvAsync(
        int periodDays,
        Guid? routeId = null,
        CancellationToken cancellationToken = default);
}
