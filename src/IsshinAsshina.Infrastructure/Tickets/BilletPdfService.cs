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
    private const float TicketWidthMm = 200;
    private const float TicketHeightMm = 82;
    private const string BrandBlue = "#3B82F6";
    private const string BrandDark = "#0B1730";
    private const string TicketPaper = "#F5F7FC";
    private const string Ink = "#0F172A";
    private const string MutedInk = "#64748B";
    private static readonly object LicenseLock = new();
    private readonly ITicketSignatureService _ticketSignatureService;

    public BilletPdfService(ITicketSignatureService ticketSignatureService)
    {
        _ticketSignatureService = ticketSignatureService;
        lock (LicenseLock)
        {
            QuestPDF.Settings.License = LicenseType.Community;
        }
    }

    public async Task<string> GenerateAsync(
        TicketPdfRequest request,
        CancellationToken cancellationToken = default)
    {
        var pdf = await GeneratePdfAsync(request, cancellationToken);
        var fileName = $"{request.TicketNumber}-{request.DepartureAt:yyyyMMdd-HHmm}.pdf";
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var safeName = new string(fileName.Select(character =>
            invalidCharacters.Contains(character) ? '-' : character).ToArray());
        var outputDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IsshinAsshina",
            "Tickets");
        Directory.CreateDirectory(outputDirectory);
        var outputPath = Path.Combine(outputDirectory, safeName);
        await File.WriteAllBytesAsync(outputPath, pdf, cancellationToken);
        return outputPath;
    }

    public async Task<byte[]> GeneratePdfAsync(
        TicketPdfRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var qrData = new TicketQrData(
            request.ReservationId,
            request.TicketNumber,
            request.SeatNumber,
            request.DepartureAt.UtcDateTime.Ticks);
        var unsignedPayload = qrData.ToPayload();
        var signature = await _ticketSignatureService.CreateSignatureAsync(unsignedPayload, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        var qrPayload = $"{unsignedPayload}|{signature}";
        var qrBytes = CreateQrPng(qrPayload);

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(new PageSize(TicketWidthMm, TicketHeightMm, Unit.Millimetre));
                page.Margin(0);
                page.DefaultTextStyle(style => style.FontSize(7).FontFamily("Lato").FontColor(Ink));
                page.Content().Column(column =>
                {
                    column.Item().Height(15, Unit.Millimetre).Background(BrandDark)
                        .PaddingHorizontal(5).Row(header =>
                        {
                            header.AutoItem().Width(10, Unit.Millimetre).Height(10, Unit.Millimetre)
                                .Background(BrandBlue).AlignCenter().AlignMiddle()
                                .Text("I").FontSize(15).Bold().FontColor(Colors.White);
                            header.RelativeItem().PaddingLeft(3, Unit.Millimetre).AlignMiddle()
                                .Column(brand =>
                                {
                                    brand.Item().Text("ISSHIN ASSHINA")
                                        .FontSize(10).Bold().FontColor(Colors.White);
                                    brand.Item().Text("TRANSPORT ROUTIER")
                                        .FontSize(5).FontColor("#BFDBFE");
                                });
                            header.AutoItem().AlignRight().AlignMiddle().Column(title =>
                            {
                                title.Item().AlignRight().Text("BILLET D'EMBARQUEMENT")
                                    .FontSize(9).Bold().FontColor(Colors.White);
                                title.Item().AlignRight().Text("VOYAGEUR")
                                    .FontSize(6).FontColor("#BFDBFE");
                            });
                        });

                    column.Item().Height(54, Unit.Millimetre).Background(TicketPaper)
                        .Row(content =>
                        {
                            content.RelativeItem().PaddingHorizontal(5, Unit.Millimetre)
                                .PaddingVertical(3, Unit.Millimetre).Row(main =>
                                {
                                    main.AutoItem().Width(23, Unit.Millimetre).Column(qr =>
                                    {
                                        qr.Item().Height(23, Unit.Millimetre)
                                            .Image(qrBytes).FitArea();
                                        qr.Item().PaddingTop(1).AlignCenter().Text("BILLET")
                                            .FontSize(5).Bold().FontColor(MutedInk);
                                    });
                                    main.RelativeItem().PaddingLeft(4, Unit.Millimetre).Column(details =>
                                    {
                                        details.Item().Row(passenger =>
                                        {
                                            passenger.RelativeItem().Column(name =>
                                            {
                                                name.Item().Text("NOM DU PASSAGER")
                                                    .FontSize(5).Bold().FontColor(MutedInk);
                                                name.Item().Text(request.PassengerName)
                                                    .FontSize(10).Bold();
                                            });
                                            passenger.AutoItem().AlignRight().Column(ticket =>
                                            {
                                                ticket.Item().AlignRight().Text("N° DE BILLET")
                                                    .FontSize(5).Bold().FontColor(MutedInk);
                                                ticket.Item().AlignRight().Text(request.TicketNumber)
                                                    .FontSize(7).Bold().FontColor(BrandBlue);
                                            });
                                        });

                                        details.Item().PaddingTop(2, Unit.Millimetre).Row(route =>
                                        {
                                            route.RelativeItem().Column(origin =>
                                            {
                                                origin.Item().Text("DÉPART DE")
                                                    .FontSize(5).Bold().FontColor(MutedInk);
                                                origin.Item().Text(request.Origin)
                                                    .FontSize(12).Bold().FontColor(BrandDark);
                                            });
                                            route.AutoItem().AlignMiddle().PaddingHorizontal(3, Unit.Millimetre)
                                                .Text("→").FontSize(12).Bold().FontColor(BrandBlue);
                                            route.RelativeItem().Column(destination =>
                                            {
                                                destination.Item().Text("ARRIVÉE À")
                                                    .FontSize(5).Bold().FontColor(MutedInk);
                                                destination.Item().Text(request.Destination)
                                                    .FontSize(12).Bold().FontColor(BrandDark);
                                            });
                                        });

                                        details.Item().PaddingTop(2, Unit.Millimetre).Row(travel =>
                                        {
                                            travel.RelativeItem().Column(date =>
                                            {
                                                date.Item().Text("DATE & HEURE")
                                                    .FontSize(5).Bold().FontColor(MutedInk);
                                                date.Item().Text(request.DepartureAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"))
                                                    .FontSize(8).Bold();
                                            });
                                            travel.RelativeItem().Column(bus =>
                                            {
                                                bus.Item().Text("BUS")
                                                    .FontSize(5).Bold().FontColor(MutedInk);
                                                bus.Item().Text(request.BusRegistration).FontSize(8).Bold();
                                            });
                                            travel.RelativeItem().Column(seat =>
                                            {
                                                seat.Item().Text("SIÈGE")
                                                    .FontSize(5).Bold().FontColor(MutedInk);
                                                seat.Item().Text(request.SeatNumber)
                                                    .FontSize(10).Bold().FontColor(BrandBlue);
                                            });
                                            travel.RelativeItem().AlignRight().Column(fare =>
                                            {
                                                fare.Item().AlignRight().Text("TARIF")
                                                    .FontSize(5).Bold().FontColor(MutedInk);
                                                fare.Item().AlignRight().Text($"{request.Fare:N0} FCFA")
                                                    .FontSize(8).Bold();
                                            });
                                        });
                                        details.Item().PaddingTop(1, Unit.Millimetre)
                                            .Text($"{request.TicketClass} — franchise bagage : {request.IncludedBaggageKg} kg")
                                            .FontSize(5).Bold().FontColor(MutedInk);
                                    });
                                });

                            content.AutoItem().Width(3, Unit.Millimetre)
                                .Height(49, Unit.Millimetre)
                                .Svg(SvgImage.FromText(
                                    "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"4\" height=\"100\" viewBox=\"0 0 4 100\">" +
                                    "<path d=\"M2 0V100\" stroke=\"#94A3B8\" stroke-width=\"1\" stroke-dasharray=\"3 3\"/>" +
                                    "</svg>"))
                                .FitArea();

                            content.AutoItem().Width(40, Unit.Millimetre).Height(54, Unit.Millimetre)
                                .Background("#E8EEF9").Padding(3, Unit.Millimetre).Column(stub =>
                                {
                                    stub.Item().Text("ISSHIN ASSHINA")
                                        .FontSize(6).Bold().FontColor(BrandBlue);
                                    stub.Item().PaddingTop(2).Text("PASSAGER")
                                        .FontSize(5).Bold().FontColor(MutedInk);
                                    stub.Item().Text(request.PassengerName)
                                        .FontSize(7).Bold();
                                    stub.Item().PaddingTop(2).Row(route =>
                                    {
                                        route.RelativeItem().Column(origin =>
                                        {
                                            origin.Item().Text("DE").FontSize(4).FontColor(MutedInk);
                                            origin.Item().Text(request.Origin).FontSize(6).Bold();
                                        });
                                        route.RelativeItem().Column(destination =>
                                        {
                                            destination.Item().Text("À").FontSize(4).FontColor(MutedInk);
                                            destination.Item().Text(request.Destination).FontSize(6).Bold();
                                        });
                                    });
                                    stub.Item().PaddingTop(2).Row(travel =>
                                    {
                                        travel.RelativeItem().Column(date =>
                                        {
                                            date.Item().Text("DÉPART").FontSize(4).FontColor(MutedInk);
                                            date.Item().Text(request.DepartureAt.ToLocalTime().ToString("dd/MM HH:mm"))
                                                .FontSize(6).Bold();
                                        });
                                        travel.RelativeItem().Column(seat =>
                                        {
                                            seat.Item().Text("SIÈGE").FontSize(4).FontColor(MutedInk);
                                            seat.Item().Text(request.SeatNumber).FontSize(7).Bold();
                                        });
                                    });
                                    stub.Item().PaddingTop(1).Text(
                                        $"{request.TicketClass} — {request.IncludedBaggageKg} kg bagages")
                                        .FontSize(4).FontColor(MutedInk);
                                    stub.Item().PaddingTop(2).Height(8, Unit.Millimetre)
                                        .Svg(SvgImage.FromText(CreateBarcodeSvg(request.TicketNumber)))
                                        .FitArea();
                                    stub.Item().AlignCenter().Text(request.TicketNumber)
                                        .FontSize(4).FontColor(MutedInk);
                                });
                        });

                    column.Item().Height(13, Unit.Millimetre).Background(BrandBlue)
                        .PaddingHorizontal(5, Unit.Millimetre).Row(footer =>
                        {
                            footer.RelativeItem().AlignMiddle().Text("ISSHIN ASSHINA")
                                .FontSize(8).Bold().FontColor(Colors.White);
                            footer.RelativeItem().AlignRight().AlignMiddle()
                                .Text("Présentez-vous 30 minutes avant le départ")
                                .FontSize(6).FontColor(Colors.White);
                        });
                });
            });
        }).GeneratePdf();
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
                    $"<rect x=\"{index * 3}\" y=\"0\" width=\"2\" height=\"70\" fill=\"#0B1730\"/>");
            }
        }

        return
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"288\" height=\"70\" viewBox=\"0 0 288 70\">" +
            "<rect width=\"288\" height=\"70\" fill=\"#E8EEF9\"/>" +
            rectangles +
            "</svg>";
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

    private static byte[] CreateQrPng(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var qrCodeData = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(qrCodeData);
        return qrCode.GetGraphic(
            20,
            [11, 23, 48, 255],
            [245, 247, 252, 255],
            true);
    }
}
