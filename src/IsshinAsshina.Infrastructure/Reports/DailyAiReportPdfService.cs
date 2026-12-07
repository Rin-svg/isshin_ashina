using System.Globalization;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace IsshinAsshina.Infrastructure.Reports;

public sealed class DailyAiReportPdfService(string reportsDirectory) : IDailyAiReportPdfService
{
    private const string AgencyMarkSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" width="170" height="110" viewBox="0 0 170 110">
          <polygon points="8,42 85,82 85,105 8,65" fill="#0750B6" stroke="#1688FF" stroke-width="1.5"/>
          <polygon points="85,82 162,42 162,65 85,105" fill="#0878E8" stroke="#1688FF" stroke-width="1.5"/>
          <polygon points="85,5 162,44 123,44 85,25" fill="#69D4FF" stroke="#45C4FF" stroke-width="1.5"/>
          <polygon points="162,44 85,83 85,64 123,44" fill="#159BFF" stroke="#31B5FF" stroke-width="1.5"/>
          <polygon points="85,83 8,44 47,44 85,64" fill="#168FFF" stroke="#42C4FF" stroke-width="1.5"/>
          <polygon points="8,44 85,5 85,25 47,44" fill="#8CE2FF" stroke="#73D9FF" stroke-width="1.5"/>
        </svg>
        """;

    static DailyAiReportPdfService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<string> GenerateAsync(
        DailyAiReport report,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        var path = Path.Combine(reportsDirectory, $"rapport-ia-{report.ReportDate:yyyy-MM-dd}.pdf");
        Directory.CreateDirectory(reportsDirectory);
        var pdf = await Task.Run(() => BuildPdf(report), cancellationToken);
        await File.WriteAllBytesAsync(path, pdf, cancellationToken);
        return path;
    }

    internal static byte[] BuildPdf(DailyAiReport report)
    {
        var culture = CultureInfo.GetCultureInfo("fr-FR");
        var sections = ParseSections(report.Content);
        var generatedAt = TimeZoneInfo.ConvertTime(report.GeneratedAtUtc, TimeZoneInfo.Local);

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.MarginHorizontal(42);
                page.MarginTop(30);
                page.MarginBottom(34);
                page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(10).FontColor("#263A5B"));
                page.Header().PaddingBottom(12).Column(header =>
                {
                    header.Item().Row(row =>
                    {
                        row.ConstantItem(42).Height(36)
                            .Svg(SvgImage.FromText(AgencyMarkSvg))
                            .FitArea();
                        row.RelativeItem().PaddingLeft(10).AlignMiddle().Column(brand =>
                        {
                            brand.Item().Text("ISSHIN ASSHINA").FontSize(12).Bold().FontColor("#1F3B73");
                            brand.Item().PaddingTop(2)
                                .Text("TRANSPORT · INTELLIGENCE OPÉRATIONNELLE")
                                .FontSize(7).FontColor("#52709D");
                        });
                        row.AutoItem().AlignMiddle().Background("#EAF1FB").PaddingHorizontal(11)
                            .PaddingVertical(7).Text("RAPPORT IA").FontSize(8).Bold().FontColor("#1F3B73");
                    });
                    header.Item().PaddingTop(8).LineHorizontal(1.3f).LineColor("#1F3B73");
                });

                page.Content().PaddingTop(10).Column(content =>
                {
                    content.Spacing(14);
                    content.Item().Column(title =>
                    {
                        title.Item().Text("Rapport d'activité quotidien")
                            .FontSize(25).Bold().FontColor("#1F3B73");
                        title.Item().PaddingTop(3)
                            .Text("Synthèse de l'activité du réseau et points de suivi opérationnel")
                            .FontSize(9).FontColor("#52709D");
                    });

                    content.Item().Background("#F0F4FA").Padding(12).Row(metadata =>
                    {
                        MetadataCell(metadata, "JOUR OBSERVÉ", report.ReportDate.ToString("dddd dd MMMM yyyy", culture));
                        MetadataCell(metadata, "GÉNÉRÉ LE", generatedAt.ToString("dd/MM/yyyy · HH:mm", culture));
                        MetadataCell(metadata, "SOURCE", "Indicateurs agrégés");
                    });

                    content.Item().PaddingTop(2).Column(timeline =>
                    {
                        timeline.Spacing(0);
                        for (var index = 0; index < sections.Count; index++)
                        {
                            var section = sections[index];
                            timeline.Item().Row(row =>
                            {
                                row.ConstantItem(40).AlignTop().PaddingTop(1)
                                    .Svg(SvgImage.FromText(CreateSectionMarkerSvg(index + 1)))
                                    .FitArea();
                                row.RelativeItem().PaddingLeft(8).PaddingBottom(13)
                                    .BorderBottom(0.7f).BorderColor("#C8D7EC")
                                    .Column(sectionContent =>
                                {
                                    sectionContent.Spacing(7);
                                    sectionContent.Item().Text(section.Title)
                                        .FontSize(13).Bold().FontColor("#1F3B73");
                                    foreach (var line in section.Lines)
                                    {
                                        sectionContent.Item().Element(container => RenderLine(container, line));
                                    }
                                });
                            });

                            if (index < sections.Count - 1)
                            {
                                timeline.Item().PaddingLeft(18)
                                    .Width(2).Height(16).Background("#1F3B73");
                            }
                        }
                    });

                    content.Item().PaddingTop(2).Background("#EAF1FB").Padding(12).Column(summary =>
                    {
                        summary.Item().Text("SYNTHÈSE")
                            .FontSize(8).Bold().FontColor("#52709D");
                        summary.Item().PaddingTop(4).Text(
                            "Rapport généré automatiquement à partir de données opérationnelles agrégées.")
                            .FontSize(9).FontColor("#263A5B");
                    });
                });

                page.Footer().PaddingTop(8).Column(footer =>
                {
                    footer.Item().LineHorizontal(0.8f).LineColor("#1F3B73");
                    footer.Item().PaddingTop(6).Row(row =>
                    {
                        row.RelativeItem().Text("Document confidentiel · Isshin Asshina")
                            .FontSize(7).FontColor("#52709D");
                        row.AutoItem().Text(text =>
                        {
                            text.Span("Page ").FontSize(7).FontColor("#52709D");
                            text.CurrentPageNumber().FontSize(7).FontColor("#52709D");
                            text.Span(" / ").FontSize(7).FontColor("#52709D");
                            text.TotalPages().FontSize(7).FontColor("#52709D");
                        });
                    });
                });
            });
        }).GeneratePdf();
    }

    private static void MetadataCell(QuestPDF.Fluent.RowDescriptor row, string label, string value)
    {
        row.RelativeItem().Column(cell =>
        {
            cell.Item().Text(label).FontSize(7).Bold().FontColor("#52709D");
            cell.Item().PaddingTop(4).Text(value).FontSize(9).Bold().FontColor("#1F3B73");
        });
    }

    private static string CreateSectionMarkerSvg(int number) => $"""
        <svg xmlns="http://www.w3.org/2000/svg" width="40" height="40" viewBox="0 0 40 40">
          <circle cx="20" cy="20" r="17.5" fill="#EAF1FB" stroke="#1F3B73" stroke-width="1.8"/>
          <text x="20" y="24" text-anchor="middle" font-family="Lato, sans-serif"
                font-size="12" font-weight="700" fill="#1F3B73">{number}</text>
        </svg>
        """;

    private static IReadOnlyList<ReportSection> ParseSections(string content)
    {
        var sections = new List<ReportSection>();
        string? currentTitle = null;
        var currentLines = new List<string>();
        foreach (var rawLine in content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.Length > 4 && line.StartsWith("**", StringComparison.Ordinal)
                && line.EndsWith("**", StringComparison.Ordinal))
            {
                if (currentTitle is not null || currentLines.Count > 0)
                {
                    AddSection();
                }

                currentTitle = line[2..^2].Trim();
            }
            else
            {
                currentLines.Add(line);
            }
        }

        if (currentTitle is not null || currentLines.Count > 0)
        {
            AddSection();
        }

        if (sections.Count == 0)
        {
            sections.Add(new ReportSection("Synthèse", []));
        }

        return sections;

        void AddSection()
        {
            sections.Add(new ReportSection(currentTitle ?? "Synthèse", currentLines.ToArray()));
            currentTitle = null;
            currentLines.Clear();
        }
    }

    private static void RenderLine(IContainer container, string line)
    {
        var isBullet = line.StartsWith("- ", StringComparison.Ordinal)
            || line.StartsWith("• ", StringComparison.Ordinal);
        var normalized = isBullet ? line[2..].Trim() : line;
        if (!isBullet)
        {
            container.Text(normalized).FontSize(9).LineHeight(1.35f).FontColor("#334B6C");
            return;
        }

        container.Row(row =>
        {
            row.ConstantItem(12).Text("•").FontSize(10).Bold().FontColor("#2878D0");
            row.RelativeItem().Text(normalized).FontSize(9).LineHeight(1.35f).FontColor("#334B6C");
        });
    }

    private sealed record ReportSection(string Title, IReadOnlyList<string> Lines);
}
