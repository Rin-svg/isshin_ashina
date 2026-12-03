using System;

namespace IsshinAsshina.Core.Reservations.Services;

using IsshinAsshina.Core.Reservations.Domain;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using QRCoder;
using System.IO;

public class BilletPdfGenerator
{
    // 210 mm × 80 mm
    private static readonly PageSize TicketSize = new(595.28f, 226.77f);

    public byte[] Generate(Billet billet, string depart, string destination, DateTime dateHeureDepart)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        var qrBytes = GenerateQrCode(billet.NumeroBillet);

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(TicketSize);
                page.Margin(12);
                page.DefaultTextStyle(x => x.FontSize(9).FontFamily("Arial"));

                page.Content().Column(col =>
                {
                    // En-tête
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text("AGENCE DE VOYAGE").Bold().FontSize(14);
                        row.ConstantItem(120).AlignRight().Text(billet.NumeroBillet).Bold().FontSize(11);
                    });

                    col.Item().PaddingVertical(4).LineHorizontal(1).LineColor(Colors.Grey.Medium);

                    // Infos principales
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text($"Passager : {billet.NomPassager}").Bold();
                            c.Item().Text($"Départ : {depart}");
                            c.Item().Text($"Destination : {destination}");
                            c.Item().Text($"Date/Heure : {dateHeureDepart:dd/MM/yyyy HH:mm}");
                        });

                        row.ConstantItem(90).Column(c =>
                        {
                            c.Item().Text($"Siège : {billet.NumeroSiege}").Bold().FontSize(12);
                            c.Item().Text($"Bus : {billet.BusId}");
                            c.Item().Text($"Prix : {billet.Prix:N0} FCFA").Bold();
                        });
                    });

                    col.Item().PaddingTop(6).Row(row =>
                    {
                        row.RelativeItem().Text($"Émis le {billet.DateEmission:dd/MM/yyyy HH:mm}");
                        row.ConstantItem(70).Height(60).Image(qrBytes);
                    });
                });
            });
        });

        return document.GeneratePdf();
    }

    private static byte[] GenerateQrCode(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(data);
        return qrCode.GetGraphic(5);
    }
}
