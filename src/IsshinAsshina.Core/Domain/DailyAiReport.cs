namespace IsshinAsshina.Core.Domain;

public sealed record DailyAiReport(
    DateOnly ReportDate,
    DateTimeOffset GeneratedAtUtc,
    string Content);
