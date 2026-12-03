using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace IsshinAsshina.Infrastructure.Invoices;

public sealed class InvoicePdfService : IInvoicePdfService
{
    private static readonly object LicenseLock = new();

    public InvoicePdfService()
    {
        lock (LicenseLock)
        {
            QuestPDF.Settings.License = LicenseType.Community;
        }
    }

    public async Task<byte[]> GenerateAsync(
        InvoicePdfRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateRequest(request);

        return await Task.Run(() => Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(10).FontColor("#0F172A"));
                page.Content().Column(column =>
                {
                    column.Item().Background("#0B1730").Padding(16).Row(header =>
                    {
                        header.RelativeItem().Column(brand =>
                        {
                            brand.Item().Text("ISSHIN ASSHINA").FontSize(18).Bold().FontColor(Colors.White);
                            brand.Item().Text("TRANSPORT ROUTIER").FontSize(9).FontColor("#BFDBFE");
                        });
                        header.RelativeItem().AlignRight().Column(invoice =>
                        {
                            invoice.Item().AlignRight().Text("FACTURE / REÇU")
                                .FontSize(15).Bold().FontColor(Colors.White);
                            invoice.Item().AlignRight().Text(request.InvoiceNumber)
                                .FontSize(9).FontColor("#BFDBFE");
                        });
                    });

                    column.Item().PaddingVertical(18).Row(details =>
                    {
                        details.RelativeItem().Column(customer =>
                        {
                            customer.Item().Text("CLIENT").FontSize(8).Bold().FontColor("#64748B");
                            customer.Item().PaddingTop(4).Text(request.PassengerName).FontSize(12).Bold();
                        });
                        details.RelativeItem().AlignRight().Column(date =>
                        {
                            date.Item().AlignRight().Text("DATE D'ÉMISSION")
                                .FontSize(8).Bold().FontColor("#64748B");
                            date.Item().PaddingTop(4).AlignRight()
                                .Text(request.IssuedAtUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));
                        });
                    });

                    column.Item().Background("#EFF4FC").Padding(12).Column(trip =>
                    {
                        trip.Item().Text($"{request.Origin} → {request.Destination}").FontSize(14).Bold();
                        trip.Item().PaddingTop(5).Text($"Bus {request.BusRegistration} — siège {request.SeatNumber}");
                        trip.Item().Text(
                            $"Formule : {GetCategoryDisplayName(request.TicketCategory)} / {request.TravelClassName}");
                        trip.Item().Text($"Franchise bagage incluse : {request.IncludedBaggageKg} kg");
                    });

                    column.Item().PaddingTop(20).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(4);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(2);
                        });
                        table.Header(header =>
                        {
                            header.Cell().Background("#0B1730").Padding(8)
                                .Text("DÉSIGNATION").Bold().FontColor(Colors.White);
                            header.Cell().Background("#0B1730").Padding(8)
                                .AlignRight().Text("QTÉ").Bold().FontColor(Colors.White);
                            header.Cell().Background("#0B1730").Padding(8)
                                .AlignRight().Text("MONTANT").Bold().FontColor(Colors.White);
                        });
                        table.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(8)
                            .Text($"Billet de transport — {request.Origin} vers {request.Destination}");
                        table.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(8)
                            .AlignRight().Text("1");
                        table.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(8)
                            .AlignRight().Text($"{request.Amount:N0} FCFA");
                    });

                    column.Item().PaddingTop(14).AlignRight()
                        .Text($"TOTAL PAYÉ : {request.Amount:N0} FCFA").FontSize(14).Bold().FontColor("#2563EB");
                    column.Item().PaddingTop(30).Text(
                        "Document généré par Isshin Asshina. Conservez-le avec votre billet.")
                        .FontSize(8).FontColor("#64748B");
                    column.Item().PaddingTop(4).Text(
                        "Les mentions légales et fiscales doivent être complétées selon les obligations de l'agence.")
                        .FontSize(8).FontColor("#64748B");
                });
            });
        }).GeneratePdf(), cancellationToken);
    }

    private static void ValidateRequest(InvoicePdfRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.InvoiceNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.PassengerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Origin);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Destination);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.BusRegistration);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SeatNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.TravelClassName);
        if (request.IssuedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date de facture doit être exprimée en UTC.", nameof(request));
        }

        if (request.Amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Le montant de la facture doit être positif.");
        }

        if (!Enum.IsDefined(request.TicketCategory) || request.IncludedBaggageKg is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "La formule du billet est invalide.");
        }
    }

    private static string GetCategoryDisplayName(TicketCategory category) => category switch
    {
        TicketCategory.Standard => "Simple",
        TicketCategory.Vip => "VIP",
        TicketCategory.Child => "Enfant",
        _ => "Inconnue"
    };
}
