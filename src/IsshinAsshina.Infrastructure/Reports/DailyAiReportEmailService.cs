using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Invoices;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IsshinAsshina.Infrastructure.Reports;

public sealed class DailyAiReportEmailService(
    IsshinDbContext context,
    SmtpEmailSettings settings,
    IDailyAiReportEmailTransport transport,
    TimeProvider timeProvider,
    ILogger<DailyAiReportEmailService> logger)
{
    private static readonly SemaphoreSlim DeliveryLock = new(1, 1);

    public async Task SendIfNotSentAsync(DailyAiReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        await DeliveryLock.WaitAsync(cancellationToken);
        try
        {
            var storedReport = await context.DailyAiReports.SingleOrDefaultAsync(
                item => item.ReportDate == report.ReportDate,
                cancellationToken)
                ?? throw new InvalidOperationException("Le rapport quotidien n'est pas enregistré.");
            if (storedReport.EmailSentAtUtc is not null)
            {
                return;
            }

            var storedEmails = await context.Users.AsNoTracking()
                .Where(user => user.Role == UserRole.Administrator
                    && user.IsActive
                    && user.Email != null
                    && user.Email != "")
                .OrderBy(user => user.Username)
                .Select(user => user.Email!)
                .ToListAsync(cancellationToken);
            if (storedEmails.Count == 0)
            {
                throw new InvalidOperationException(
                    "Aucune adresse courriel n'est configurée pour un administrateur actif.");
            }

            var recipients = storedEmails
                .Select(email => InvoiceEmailService.ParseEmailAddress(email, nameof(email)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            settings.Validate();
            var pdf = DailyAiReportPdfService.BuildPdf(storedReport);
            await transport.SendAsync(settings, recipients, storedReport.ReportDate, pdf, cancellationToken);
            storedReport.EmailSentAtUtc = timeProvider.GetUtcNow();
            await context.SaveChangesAsync(cancellationToken);
            report.EmailSentAtUtc = storedReport.EmailSentAtUtc;
            logger.LogInformation(
                new EventId(0, nameof(SendIfNotSentAsync)),
                null,
                "Rapport IA du {ReportDate} envoyé à {RecipientCount} administrateur(s).",
                report.ReportDate,
                recipients.Length);
        }
        finally
        {
            DeliveryLock.Release();
        }
    }
}
