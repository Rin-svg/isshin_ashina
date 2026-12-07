using System.Globalization;
using System.Text;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace IsshinAsshina.Infrastructure;

public sealed class AgencyReportService(
    IDashboardService dashboardService,
    IAuthorizationService authorizationService,
    TimeProvider timeProvider,
    string reportsDirectory) : IAgencyReportService
{
    private static readonly object LicenseLock = new();

    static AgencyReportService()
    {
        lock (LicenseLock)
        {
            QuestPDF.Settings.License = LicenseType.Community;
        }
    }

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
            $"rapport-{reportType}-{generatedAt:yyyyMMdd-HHmmssfff}.pdf");

        Directory.CreateDirectory(reportsDirectory);
        cancellationToken.ThrowIfCancellationRequested();
        var pdf = await Task.Run(
            () => BuildPdf(reportType, startDate, endDate, localGeneratedAt, snapshot),
            cancellationToken);
        await File.WriteAllBytesAsync(reportPath, pdf, cancellationToken);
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

    private static byte[] BuildPdf(
        string reportType,
        DateTime startDate,
        DateTime endDate,
        DateTimeOffset generatedAt,
        DashboardSnapshot snapshot)
    {
        var culture = CultureInfo.GetCultureInfo("fr-FR");
        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(9).FontColor("#172033"));
                page.Header().Column(header =>
                {
                    header.Item().Background("#0B1730").Padding(20).Row(row =>
                    {
                        row.RelativeItem().Column(brand =>
                        {
                            brand.Item().Text("ISSHIN ASSHINA").FontSize(18).Bold().FontColor(Colors.White);
                            brand.Item().PaddingTop(3).Text("TRANSPORT ROUTIER · RAPPORT DE GESTION")
                                .FontSize(8).FontColor("#BFDBFE");
                        });
                        row.AutoItem().AlignRight().AlignMiddle().Background("#2563EB").PaddingHorizontal(12)
                            .PaddingVertical(7).Text(reportType.ToUpper(culture))
                            .FontSize(9).Bold().FontColor(Colors.White);
                    });
                    header.Item().PaddingTop(14).Row(row =>
                    {
                        row.RelativeItem().Column(period =>
                        {
                            period.Item().Text($"Rapport {reportType}").FontSize(20).Bold().FontColor("#0B1730");
                            period.Item().PaddingTop(3).Text(
                                $"Période : {startDate.ToString("dd/MM/yyyy", culture)} – {endDate.ToString("dd/MM/yyyy", culture)}")
                                .FontSize(9).FontColor("#64748B");
                        });
                        row.AutoItem().AlignRight().AlignBottom().Text(
                            $"Édité le {generatedAt.ToString("dd/MM/yyyy à HH:mm", culture)}")
                            .FontSize(8).FontColor("#64748B");
                    });
                    header.Item().PaddingTop(12).LineHorizontal(1).LineColor("#E2E8F0");
                });

                page.Content().PaddingTop(16).Column(content =>
                {
                    content.Spacing(14);
                    content.Item().Row(row =>
                    {
                        row.Spacing(8);
                        row.RelativeItem().Element(container => MetricCard(
                            container,
                            "REVENUS ENCAISSÉS",
                            snapshot.Revenue is { } revenue ? $"{revenue.ToString("N0", culture)} FCFA" : "Non disponible",
                            "#2563EB"));
                        row.RelativeItem().Element(container => MetricCard(
                            container,
                            "TAUX D'OCCUPATION",
                            $"{snapshot.OccupancyPercentage.ToString("N1", culture)} %",
                            "#0F766E"));
                        row.RelativeItem().Element(container => MetricCard(
                            container,
                            "RÉSERVATIONS ACTIVES",
                            snapshot.ActiveReservationCount.ToString("N0", culture),
                            "#7C3AED"));
                    });

                    content.Item().Row(row =>
                    {
                        row.Spacing(8);
                        row.RelativeItem().Element(container => MetricCard(
                            container,
                            "DÉPARTS AUJOURD'HUI",
                            snapshot.DeparturesToday.ToString("N0", culture),
                            "#D97706"));
                        row.RelativeItem().Element(container => MetricCard(
                            container,
                            "DÉPARTS À VENIR",
                            snapshot.DepartureCount.ToString("N0", culture),
                            "#0891B2"));
                        row.RelativeItem().Element(container => MetricCard(
                            container,
                            "ANNULATIONS · REMBOURSEMENTS",
                            $"{snapshot.CancelledReservationCount:N0} · {snapshot.RefundedAmount.ToString("N0", culture)} FCFA",
                            "#DC2626"));
                    });

                    content.Item().Element(container => SectionTitle(container, "Ventes par classe"));
                    if (snapshot.TopTravelClasses.Count == 0)
                    {
                        content.Item().Element(container => EmptyState(container, "Aucune vente enregistrée sur cette période."));
                    }
                    else
                    {
                        content.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(4);
                                columns.RelativeColumn(1);
                            });
                            table.Header(header =>
                            {
                                TableHeader(header.Cell(), "CLASSE");
                                TableHeader(header.Cell().AlignRight(), "BILLETS");
                            });
                            foreach (var item in snapshot.TopTravelClasses)
                            {
                                table.Cell().Element(TableCell).Text(item.Name);
                                table.Cell().Element(TableCell).AlignRight().Text(item.TicketsSold.ToString("N0", culture));
                            }
                        });
                    }

                    content.Item().Element(container => SectionTitle(container, "Ventes par trajet"));
                    if (snapshot.SalesByRoute.Count == 0)
                    {
                        content.Item().Element(container => EmptyState(container, "Aucune vente par trajet à afficher."));
                    }
                    else
                    {
                        content.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(4);
                                columns.RelativeColumn(1);
                                columns.RelativeColumn(2);
                            });
                            table.Header(header =>
                            {
                                TableHeader(header.Cell(), "TRAJET");
                                TableHeader(header.Cell().AlignRight(), "BILLETS");
                                TableHeader(header.Cell().AlignRight(), "REVENUS");
                            });
                            foreach (var item in snapshot.SalesByRoute)
                            {
                                table.Cell().Element(TableCell).Text(item.RouteName);
                                table.Cell().Element(TableCell).AlignRight().Text(item.TicketsSold.ToString("N0", culture));
                                table.Cell().Element(TableCell).AlignRight()
                                    .Text($"{item.Revenue.ToString("N0", culture)} FCFA");
                            }
                        });
                    }

                    if (snapshot.Anomalies.Count > 0)
                    {
                        content.Item().Element(container => SectionTitle(container, "Points d'attention"));
                        foreach (var anomaly in snapshot.Anomalies)
                        {
                            content.Item().Background("#FFF7ED").BorderLeft(3).BorderColor("#F59E0B")
                                .Padding(9).Text(anomaly.Message).FontSize(8).FontColor("#7C2D12");
                        }
                    }

                    content.Item().PaddingTop(2).Text(
                        "Synthèse calculée à partir des données enregistrées. Les rapports n'incluent aucune donnée nominative.")
                        .FontSize(7).FontColor("#64748B");
                });

                page.Footer().PaddingTop(8).BorderTop(1).BorderColor("#E2E8F0").Row(row =>
                {
                    row.RelativeItem().Text("ISSHIN ASSHINA · DOCUMENT INTERNE")
                        .FontSize(7).FontColor("#64748B");
                    row.AutoItem().Text(text =>
                    {
                        text.Span("Page ").FontSize(7).FontColor("#64748B");
                        text.CurrentPageNumber().FontSize(7).FontColor("#64748B");
                    });
                });
            });
        }).GeneratePdf();
    }

    private static void MetricCard(IContainer container, string label, string value, string accentColor)
    {
        container.Background("#F1F5FB").BorderLeft(3).BorderColor(accentColor).Padding(11).Column(card =>
        {
            card.Item().Text(label).FontSize(7).Bold().FontColor("#64748B");
            card.Item().PaddingTop(7).Text(value).FontSize(13).Bold().FontColor("#0B1730");
        });
    }

    private static void SectionTitle(IContainer container, string title) =>
        container.PaddingTop(2).Text(title).FontSize(12).Bold().FontColor("#0B1730");

    private static void EmptyState(IContainer container, string message) =>
        container.Background("#F8FAFC").Padding(10).Text(message).FontColor("#64748B").FontSize(8);

    private static IContainer TableCell(IContainer container) =>
        container.BorderBottom(1).BorderColor("#E2E8F0").PaddingVertical(7).PaddingHorizontal(6);

    private static void TableHeader(IContainer container, string text) =>
        container.Background("#0B1730").Padding(7).Text(text).FontSize(7).Bold().FontColor(Colors.White);

    private static string CsvCell(string value)
    {
        var safeValue = value.Length > 0 && value[0] is '=' or '+' or '-' or '@'
            ? "'" + value
            : value;
        return "\"" + safeValue.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
