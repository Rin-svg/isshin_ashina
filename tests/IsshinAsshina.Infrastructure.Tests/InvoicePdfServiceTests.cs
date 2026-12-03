using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Invoices;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class InvoicePdfServiceTests
{
    [Fact]
    public async Task GenerateAsync_CreatesInvoicePdfWithValidRequest()
    {
        var service = new InvoicePdfService();

        var pdf = await service.GenerateAsync(new InvoicePdfRequest(
            "FACT-ABC123",
            new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero),
            "Voyageur",
            "Abidjan",
            "Bouaké",
            "AA-100-AA",
            "A02",
            "Simple avec bagage",
            TicketCategory.Standard,
            20,
            6000m));

        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(pdf, 0, 5));
        Assert.True(pdf.Length > 1000);
    }

    [Fact]
    public async Task GenerateAsync_RejectsInvalidInvoiceAmount()
    {
        var service = new InvoicePdfService();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GenerateAsync(new InvoicePdfRequest(
            "FACT-ABC123",
            DateTimeOffset.UtcNow,
            "Voyageur",
            "Abidjan",
            "Bouaké",
            "AA-100-AA",
            "A02",
            "Simple",
            TicketCategory.Standard,
            0,
            0m)));
    }
}
