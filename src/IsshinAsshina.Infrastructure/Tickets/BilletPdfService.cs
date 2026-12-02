using System.Security.Cryptography;
using System.Text;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace IsshinAsshina.Infrastructure.Tickets;

public sealed class BilletPdfService : IBilletPdfService
{
    private static readonly object LicenseLock = new();

    public BilletPdfService()
    {
        lock (LicenseLock)
        {
            QuestPDF.Settings.License = LicenseType.Community;
        }
    }

    public Task<string> GenerateAsync(
        TicketPdfRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var outputDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IsshinAsshina",
            "Tickets");
        Directory.CreateDirectory(outputDirectory);

        var fileName = $"ISS-{request.TicketNumber}-{request.DepartureAt:yyyyMMdd-HHmm}.pdf";
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var safeName = new string(fileName.Select(character =>
            invalidCharacters.Contains(character) ? '-' : character).ToArray());
        var outputPath = Path.Combine(outputDirectory, safeName);

        var verificationPayload = $"{request.ReservationId}|{request.TicketNumber}|{request.SeatNumber}|{request.DepartureAt:O}";
        var verificationFingerprint = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(verificationPayload)))[..16];

        var qrPayload = $"ISSIN|{request.ReservationId:N}|{request.TicketNumber}|{verificationFingerprint}";
        var qrBytes = CreateQrPng(qrPayload);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(new PageSize(80, 180, Unit.Millimetre));
                page.Margin(5, Unit.Millimetre);
                page.DefaultTextStyle(style => style.FontSize(8).FontFamily(Fonts.Arial));
                page.Content().Column(column =>
                {
                    column.Item().Element(container => RenderTicketHeader(container, "BILLET ISSHIN ASSHINA"));
                    column.Item().Height(4, Unit.Millimetre);
                    column.Item().Row(row =>
                    {
                        row.RelativeItem(2).Column(left =>
                        {
                            left.Item().Text("PASSAGER").SemiBold();
                            left.Item().Text(request.PassengerName).FontSize(11).SemiBold();
                            left.Item().Height(3, Unit.Millimetre);
                            left.Item().Text("TRAJET").SemiBold();
                            left.Item().Text($"{request.Origin} → {request.Destination}").FontSize(10).SemiBold();
                            left.Item().Height(3, Unit.Millimetre);
                            left.Item().Text($"Départ : {request.DepartureAt.ToLocalTime():dd/MM/yyyy HH:mm}");
                            left.Item().Text($"Arrivée : {request.ArrivalAt.ToLocalTime():dd/MM/yyyy HH:mm}");
                        });
                        row.RelativeItem(1).AlignRight().Column(right =>
                        {
                            right.Item().Image(qrBytes).FitArea();
                            right.Item().AlignCenter().Text(request.SeatNumber).FontSize(11).SemiBold();
                        });
                    });
                    column.Item().Height(4, Unit.Millimetre);
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Text(text =>
                        {
                            text.Span("BUS").SemiBold();
                            text.Span($"  {request.BusRegistration}");
                        });
                        row.RelativeItem().AlignRight().Text(text =>
                        {
                            text.Span("SIÈGE").SemiBold();
                            text.Span($"  {request.SeatNumber}");
                        });
                    });
                    column.Item().Height(3, Unit.Millimetre);
                    column.Item().AlignRight().Text($"{request.Fare:N0} FCFA").FontSize(16).SemiBold();
                    column.Item().Height(3, Unit.Millimetre);
                    column.Item().Element(container => RenderBarcode(container, request.TicketNumber));
                    column.Item().AlignCenter().Text(request.TicketNumber).FontSize(7).SemiBold();
                    column.Item().Height(2, Unit.Millimetre);
                    column.Item().AlignCenter().Text("PRESENTEZ CE TICKET À L'EMBARQUEMENT").FontSize(6).SemiBold();
                });
            });

            container.Page(page =>
            {
                page.Size(new PageSize(80, 180, Unit.Millimetre));
                page.Margin(5, Unit.Millimetre);
                page.DefaultTextStyle(style => style.FontSize(8).FontFamily(Fonts.Arial));
                page.Content().Column(column =>
                {
                    column.Item().Element(container => RenderTicketHeader(container, "VERSO — ISSHIN ASSHINA"));
                    column.Item().Height(5, Unit.Millimetre);
                    column.Item().Text("Informations du voyage").FontSize(11).SemiBold();
                    column.Item().Height(3, Unit.Millimetre);
                    column.Item().Text($"N° billet : {request.TicketNumber}");
                    column.Item().Text($"Passager : {request.PassengerName}");
                    column.Item().Text($"Bus : {request.BusRegistration}");
                    column.Item().Text($"Siège : {request.SeatNumber}");
                    column.Item().Text($"Trajet : {request.Origin} → {request.Destination}");
                    column.Item().Text($"Départ : {request.DepartureAt.ToLocalTime():dd/MM/yyyy HH:mm}");
                    column.Item().Text($"Arrivée : {request.ArrivalAt.ToLocalTime():dd/MM/yyyy HH:mm}");
                    column.Item().Height(5, Unit.Millimetre);
                    column.Item().Text("Conditions").FontSize(10).SemiBold();
                    column.Item().Text("Présentez-vous avant le départ. Toute modification ou duplication du billet peut entraîner son rejet.");
                    column.Item().Height(4, Unit.Millimetre);
                    column.Item().AlignCenter().Text("ÉLECTRONIQUE TICKET").SemiBold();
                    column.Item().Element(container => RenderBarcode(container, request.TicketNumber));
                    column.Item().AlignCenter().Text(request.TicketNumber).FontSize(7).SemiBold();
                });
            });
        }).GeneratePdf(outputPath);

        return Task.FromResult(outputPath);
    }

    private static void RenderTicketHeader(IContainer container, string title)
    {
        container.Background(Colors.Red.Medium).Padding(3).Row(row =>
        {
            row.RelativeItem().Text(title).FontColor(Colors.White).FontSize(10).SemiBold();
            row.AutoItem().Text("ISS").FontColor(Colors.Yellow.Medium).FontSize(12).SemiBold();
        });
    }

    private static void RenderBarcode(IContainer container, string ticketNumber)
    {
        container.Height(14, Unit.Millimetre)
            .Svg(SvgImage.FromText(CreateBarcodeSvg(ticketNumber)))
            .FitArea();
    }

    private static bool[] GetStableBars(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        var bars = new bool[96];
        for (var index = 0; index < bars.Length; index++)
        {
            bars[index] = ((hash[index / 8] >> (index % 8)) & 1) == 1;
        }

        return bars;
    }

    private static string CreateBarcodeSvg(string ticketNumber)
    {
        var bars = GetStableBars(ticketNumber);
        var rectangles = new StringBuilder();
        for (var index = 0; index < bars.Length; index++)
        {
            if (bars[index])
            {
                rectangles.Append(
                    $"<rect x=\"{index * 3}\" y=\"0\" width=\"3\" height=\"70\" fill=\"#000\"/>");
            }
        }

        return
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"288\" height=\"70\" viewBox=\"0 0 288 70\">" +
            "<rect width=\"288\" height=\"70\" fill=\"#fff\"/>" +
            rectangles +
            "</svg>";
    }

    private static byte[] CreateQrPng(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var qrCodeData = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(qrCodeData);
        return qrCode.GetGraphic(
            20,
            [0, 0, 0, 255],
            [255, 255, 255, 255],
            true);
    }
}
