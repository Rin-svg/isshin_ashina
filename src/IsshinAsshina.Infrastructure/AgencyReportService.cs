using System.Globalization;
using System.Net;
using System.Text;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Infrastructure;

public sealed class AgencyReportService(
    IDashboardService dashboardService,
    IAuthorizationService authorizationService,
    TimeProvider timeProvider,
    string reportsDirectory) : IAgencyReportService
{
    public async Task<string> GenerateAsync(
        int periodDays,
        Guid? routeId = null,
        CancellationToken cancellationToken = default)
    {
        authorizationService.RequireRole(UserRole.Administrator);
        if (periodDays is not (1 or 7))
        {
            throw new ArgumentOutOfRangeException(nameof(periodDays), "Un rapport doit être journalier ou hebdomadaire.");
        }

        var snapshot = await dashboardService.GetSnapshotAsync(periodDays, routeId, cancellationToken);
        var generatedAt = timeProvider.GetUtcNow();
        var localGeneratedAt = TimeZoneInfo.ConvertTime(generatedAt, TimeZoneInfo.Local);
        var reportType = periodDays == 1 ? "journalier" : "hebdomadaire";
        var startDate = localGeneratedAt.Date.AddDays(-(periodDays - 1));
        var endDate = localGeneratedAt.Date;
        var reportPath = Path.Combine(
            reportsDirectory,
            $"rapport-{reportType}-{generatedAt:yyyyMMdd-HHmmssfff}.html");

        Directory.CreateDirectory(reportsDirectory);
        await File.WriteAllTextAsync(
            reportPath,
            BuildHtml(reportType, startDate, endDate, localGeneratedAt, snapshot),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            cancellationToken);
        return reportPath;
    }

    public async Task<string> GenerateSalesCsvAsync(
        int periodDays,
        Guid? routeId = null,
        CancellationToken cancellationToken = default)
    {
        authorizationService.RequireRole(UserRole.Administrator);
        if (periodDays is not (1 or 7))
        {
            throw new ArgumentOutOfRangeException(
                nameof(periodDays),
                periodDays,
                "Un rapport doit être journalier ou hebdomadaire.");
        }

        var snapshot = await dashboardService.GetSnapshotAsync(periodDays, routeId, cancellationToken);
        var generatedAt = timeProvider.GetUtcNow();
        var reportType = periodDays == 1 ? "journalier" : "hebdomadaire";
        var reportPath = Path.Combine(
            reportsDirectory,
            $"ventes-{reportType}-{generatedAt:yyyyMMdd-HHmmssfff}.csv");
        var csv = new StringBuilder()
            .AppendLine("Type;Élément;Nombre;Montant FCFA")
            .Append("Synthèse;Revenus encaissés;;")
            .AppendLine(snapshot.Revenue?.ToString("0.00", CultureInfo.InvariantCulture) ?? "Non disponible")
            .Append("Synthèse;Réservations annulées;")
            .Append(snapshot.CancelledReservationCount.ToString(CultureInfo.InvariantCulture))
            .AppendLine(";")
            .Append("Synthèse;Montant remboursé;;")
            .AppendLine(snapshot.RefundedAmount.ToString("0.00", CultureInfo.InvariantCulture));
        foreach (var point in snapshot.RevenueHistory)
        {
            csv.Append("Revenu journalier;")
                .Append(CsvCell(point.Label))
                .Append(";;")
                .AppendLine(point.Revenue.ToString("0.00", CultureInfo.InvariantCulture));
        }

        foreach (var travelClass in snapshot.TopTravelClasses)
        {
            csv.Append("Ventes par classe;")
                .Append(CsvCell(travelClass.Name))
                .Append(';')
                .Append(travelClass.TicketsSold.ToString(CultureInfo.InvariantCulture))
                .AppendLine(";");
        }

        foreach (var route in snapshot.SalesByRoute)
        {
            csv.Append("Ventes par trajet;")
                .Append(CsvCell(route.RouteName))
                .Append(';')
                .Append(route.TicketsSold.ToString(CultureInfo.InvariantCulture))
                .Append(';')
                .AppendLine(route.Revenue.ToString("0.00", CultureInfo.InvariantCulture));
        }

        Directory.CreateDirectory(reportsDirectory);
        await File.WriteAllTextAsync(
            reportPath,
            csv.ToString(),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            cancellationToken);
        return reportPath;
    }

    private static string BuildHtml(
        string reportType,
        DateTime startDate,
        DateTime endDate,
        DateTimeOffset generatedAt,
        DashboardSnapshot snapshot)
    {
        var culture = CultureInfo.GetCultureInfo("fr-FR");
        var html = new StringBuilder("""
            <!doctype html>
            <html lang="fr">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>Rapport Isshin Asshina</title>
              <style>
                body { font: 16px Segoe UI, sans-serif; color: #172033; margin: 32px auto; max-width: 900px; padding: 0 20px; }
                h1 { color: #173b73; } .metrics { display: grid; grid-template-columns: repeat(auto-fit,minmax(170px,1fr)); gap: 12px; }
                .metric, li { background: #f1f5fb; border-radius: 8px; padding: 14px; }
                .label { color: #64748b; font-size: 13px; } .value { font-size: 22px; font-weight: 700; margin-top: 6px; }
              </style>
            </head>
            <body>
            """);
        html.Append("<h1>ISSHIN ASSHINA — Rapport ")
            .Append(WebUtility.HtmlEncode(reportType))
            .Append("</h1><p>Période : ")
            .Append(startDate.ToString("dd/MM/yyyy", culture))
            .Append(" – ")
            .Append(endDate.ToString("dd/MM/yyyy", culture))
            .Append("<br>Généré le ")
            .Append(generatedAt.ToString("dd/MM/yyyy à HH:mm", culture))
            .Append("</p><section class=\"metrics\">");
        AppendMetric(html, "Revenus encaissés", snapshot.Revenue is { } revenue
            ? $"{revenue.ToString("N0", culture)} FCFA"
            : "Non disponible");
        AppendMetric(html, "Départs aujourd'hui", snapshot.DeparturesToday.ToString(culture));
        AppendMetric(html, "Départs à venir", snapshot.DepartureCount.ToString(culture));
        AppendMetric(html, "Réservations actives", snapshot.ActiveReservationCount.ToString(culture));
        AppendMetric(html, "Occupation", snapshot.OccupancyPercentage.ToString("N1", culture) + " %");
        AppendMetric(html, "Réservations annulées", snapshot.CancelledReservationCount.ToString(culture));
        AppendMetric(html, "Montant remboursé", $"{snapshot.RefundedAmount.ToString("N0", culture)} FCFA");
        html.Append("</section><h2>Ventes par classe</h2><ul>");
        foreach (var item in snapshot.TopTravelClasses)
        {
            html.Append("<li>")
                .Append(WebUtility.HtmlEncode(item.Name))
                .Append(" — ")
                .Append(item.TicketsSold.ToString(culture))
                .Append(" billets</li>");
        }

        html.Append("</ul><h2>Ventes par trajet</h2><ul>");
        foreach (var item in snapshot.SalesByRoute)
        {
            html.Append("<li>")
                .Append(WebUtility.HtmlEncode(item.RouteName))
                .Append(" — ")
                .Append(item.TicketsSold.ToString(culture))
                .Append(" billets — ")
                .Append(item.Revenue.ToString("N0", culture))
                .Append(" FCFA</li>");
        }

        html.Append("</ul><h2>Alertes opérationnelles</h2><ul>");
        foreach (var anomaly in snapshot.Anomalies)
        {
            html.Append("<li>").Append(WebUtility.HtmlEncode(anomaly.Message)).Append("</li>");
        }

        html.Append("</ul></body></html>");
        return html.ToString();
    }

    private static void AppendMetric(StringBuilder html, string label, string value)
    {
        html.Append("<article class=\"metric\"><div class=\"label\">")
            .Append(WebUtility.HtmlEncode(label))
            .Append("</div><div class=\"value\">")
            .Append(WebUtility.HtmlEncode(value))
            .Append("</div></article>");
    }

    private static string CsvCell(string value)
    {
        var safeValue = value.Length > 0 && value[0] is '=' or '+' or '-' or '@'
            ? "'" + value
            : value;
        return "\"" + safeValue.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
