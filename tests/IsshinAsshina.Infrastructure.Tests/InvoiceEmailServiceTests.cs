using IsshinAsshina.Infrastructure.Invoices;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class InvoiceEmailServiceTests
{
    [Fact]
    public async Task SendInvoiceAsync_ValidatesAndDeliversPdfThroughTransport()
    {
        var transport = new FakeInvoiceEmailTransport();
        var service = new InvoiceEmailService(CreateSettings(), transport, new TestAuthorizationService(true));
        var pdf = "%PDF-test"u8.ToArray();
        var ticket = "%PDF-ticket"u8.ToArray();

        await service.SendInvoiceAsync(" client@example.com ", "FACT-ABC123", pdf, ticket);

        Assert.Equal("client@example.com", transport.RecipientAddress);
        Assert.Equal("FACT-ABC123", transport.InvoiceNumber);
        Assert.Equal(pdf, transport.Pdf);
        Assert.Equal(ticket, transport.TicketPdf);
    }

    [Theory]
    [InlineData("client@example.com\r\nBcc:attacker@example.com")]
    [InlineData("Client <client@example.com>")]
    [InlineData("not-an-email")]
    [InlineData("")]
    public async Task SendInvoiceAsync_RejectsInvalidRecipient(string recipient)
    {
        var transport = new FakeInvoiceEmailTransport();
        var service = new InvoiceEmailService(CreateSettings(), transport, new TestAuthorizationService(true));

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SendInvoiceAsync(
                recipient,
                "FACT-ABC123",
                "%PDF-test"u8.ToArray(),
                "%PDF-ticket"u8.ToArray()));

        Assert.Null(transport.RecipientAddress);
    }

    [Fact]
    public async Task SendInvoiceAsync_RejectsNonPdfAttachment()
    {
        var transport = new FakeInvoiceEmailTransport();
        var service = new InvoiceEmailService(CreateSettings(), transport, new TestAuthorizationService(true));

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SendInvoiceAsync(
                "client@example.com",
                "FACT-ABC123",
                "not a pdf"u8.ToArray(),
                "%PDF-ticket"u8.ToArray()));

        Assert.Null(transport.RecipientAddress);
    }

    [Fact]
    public async Task SendInvoiceAsync_ReportsMissingSmtpConfiguration()
    {
        var transport = new FakeInvoiceEmailTransport();
        var service = new InvoiceEmailService(
            new SmtpEmailSettings(string.Empty, 587, string.Empty, string.Empty, string.Empty, "Agency"),
            transport,
            new TestAuthorizationService(true));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.SendInvoiceAsync(
                "client@example.com",
                "FACT-ABC123",
                "%PDF-test"u8.ToArray(),
                "%PDF-ticket"u8.ToArray()));

        Assert.Contains("configuration SMTP", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(transport.RecipientAddress);
    }

    [Fact]
    public async Task SendInvoiceAsync_RejectsUnauthorizedRoleBeforeDelivery()
    {
        var transport = new FakeInvoiceEmailTransport();
        var service = new InvoiceEmailService(CreateSettings(), transport, new TestAuthorizationService(false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => service.SendInvoiceAsync(
                "client@example.com",
                "FACT-ABC123",
                "%PDF-test"u8.ToArray(),
                "%PDF-ticket"u8.ToArray()));

        Assert.Null(transport.RecipientAddress);
    }

    private static SmtpEmailSettings CreateSettings() =>
        new("smtp.example.com", 587, "sender@example.com", "smtp-secret", "sender@example.com", "Agency");

    private sealed class FakeInvoiceEmailTransport : IInvoiceEmailTransport
    {
        public string? RecipientAddress { get; private set; }
        public string? InvoiceNumber { get; private set; }
        public byte[]? Pdf { get; private set; }
        public byte[]? TicketPdf { get; private set; }

        public Task SendAsync(
            SmtpEmailSettings settings,
            string recipientAddress,
            string invoiceNumber,
            ReadOnlyMemory<byte> invoicePdf,
            ReadOnlyMemory<byte> ticketPdf,
            CancellationToken cancellationToken)
        {
            RecipientAddress = recipientAddress;
            InvoiceNumber = invoiceNumber;
            Pdf = invoicePdf.ToArray();
            TicketPdf = ticketPdf.ToArray();
            return Task.CompletedTask;
        }

    }

    private sealed class TestAuthorizationService(bool isAuthorized) : IAuthorizationService
    {
        public bool IsInRole(params UserRole[] allowedRoles) => isAuthorized;

        public void RequireRole(params UserRole[] allowedRoles)
        {
            if (!isAuthorized)
            {
                throw new UnauthorizedAccessException();
            }
        }
    }
}
