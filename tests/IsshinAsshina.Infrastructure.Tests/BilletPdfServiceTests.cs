using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Tickets;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class BilletPdfServiceTests
{
    [Fact]
    public async Task GenerateAsync_CreatesSinglePageBoardingPassAtTicketDimensions()
    {
        using var signer = new HmacTicketSignatureService(Enumerable.Range(0, 32).Select(value => (byte)value).ToArray());
        var service = new BilletPdfService(new AsynchronousTicketSignatureService(signer));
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
        Assert.Equal("ISS-TEST-0001-20260102-0800.pdf", Path.GetFileName(path));
        var pdf = await File.ReadAllBytesAsync(path);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
        Assert.True(pdf.Length > 1000);
        var pdfText = Encoding.Latin1.GetString(pdf);
        Assert.Single(Regex.Matches(pdfText, "/Type /Page\\b"));
        var mediaBox = Regex.Match(
            pdfText,
            @"/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]");
        Assert.True(mediaBox.Success, "The PDF page size should be explicitly defined.");
        var widthPoints = double.Parse(mediaBox.Groups[1].Value, CultureInfo.InvariantCulture);
        var heightPoints = double.Parse(mediaBox.Groups[2].Value, CultureInfo.InvariantCulture);
        Assert.InRange(widthPoints, 200 * 72 / 25.4 - 0.1, 200 * 72 / 25.4 + 0.1);
        Assert.InRange(heightPoints, 82 * 72 / 25.4 - 0.1, 82 * 72 / 25.4 + 0.1);
        File.Delete(path);
    }

    private sealed class AsynchronousTicketSignatureService(HmacTicketSignatureService signer)
        : ITicketSignatureService
    {
        public async Task<string> CreateSignatureAsync(
            string payload,
            CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            return signer.CreateSignature(payload);
        }

        public async Task<bool> VerifySignatureAsync(
            string payload,
            string signature,
            CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            return signer.VerifySignature(payload, signature);
        }
    }
}
