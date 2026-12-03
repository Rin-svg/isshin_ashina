namespace IsshinAsshina.Core.Abstractions;

public interface IAgencyReportService
{
    Task<string> GenerateAsync(
        int periodDays,
        Guid? routeId = null,
        CancellationToken cancellationToken = default);
}
