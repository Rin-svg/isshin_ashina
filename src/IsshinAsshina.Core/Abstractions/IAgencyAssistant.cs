using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IAgencyAssistant
{
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);

    Task<AssistantResult> AskAsync(
        string question,
        DashboardSnapshot snapshot,
        CancellationToken cancellationToken = default);
}
