using System.Text;
using System.Text.RegularExpressions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Tickets;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class BilletPdfServiceTests
{
    [Fact]
    public async Task GenerateAsync_CreatesTwoSidedThermalPdf()
    {
        var service = new BilletPdfService();
        var request = new TicketPdfRequest(
            Guid.NewGuid(),
            "Voyageur Test",
            "Abidjan",
            "Bouaké",
            "AA-100-AA",
            "A02",
            new DateTimeOffset(2026, 1, 2, 8, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero),
            12500,
            "ISS-TEST-0001");

        var path = await service.GenerateAsync(request);

        Assert.True(File.Exists(path));
        var pdf = await File.ReadAllBytesAsync(path);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
        Assert.True(pdf.Length > 1000);
        var pdfText = Encoding.Latin1.GetString(pdf);
        Assert.True(Regex.Matches(pdfText, "/Type /Page\\b").Count == 2);
        File.Delete(path);
    }
}
