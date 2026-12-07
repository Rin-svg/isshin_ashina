using System.Reflection;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Invoices;
using Microsoft.Extensions.Logging.Abstractions;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class InvoiceDeliveryServiceTests
{
    [Fact]
    public async Task SendInvoiceAsync_GeneratesAndSendsInvoiceForPaidReservation()
    {
        var reservationId = Guid.NewGuid();
        var departureId = Guid.NewGuid();
        var reservations = CreateReservationService(
            [new ReservationListItem(
                reservationId,
                departureId,
                "A02",
                "Voyageur Test",
                ReservationStatus.Paid,
                DateTimeOffset.UtcNow,
                "Confort",
                12500,
                TicketCategory.Standard,
                20)],
            [new DepartureListItem(
                departureId,
                Guid.NewGuid(),
                "AA-100-AA",
                Guid.NewGuid(),
                "Abidjan",
                "Bouaké",
                DateTimeOffset.UtcNow.AddDays(1),
                DateTimeOffset.UtcNow.AddDays(1).AddHours(3),
                40)]);
        var pdf = new CapturingInvoicePdfService();
        var email = new CapturingInvoiceEmailService();
        var service = new InvoiceDeliveryService(
            reservations,
            pdf,
            email,
            new TestAuthorizationService(true),
            NullLogger<InvoiceDeliveryService>.Instance);

        var invoiceNumber = await service.SendInvoiceAsync(reservationId, departureId, "client@example.com");

        Assert.Equal($"FACT-{reservationId:N}".ToUpperInvariant(), invoiceNumber);
        Assert.Equal("Voyageur Test", pdf.Request?.PassengerName);
        Assert.Equal(12500m, pdf.Request?.Amount);
        Assert.Equal(("client@example.com", invoiceNumber), email.SentInvoice);
    }

    [Fact]
    public async Task SendInvoiceAsync_RejectsUnpaidReservationBeforeGeneratingInvoice()
    {
        var departureId = Guid.NewGuid();
        var reservation = new ReservationListItem(
            Guid.NewGuid(),
            departureId,
            "A02",
            "Voyageur Test",
            ReservationStatus.Reserved,
            DateTimeOffset.UtcNow);
        var pdf = new CapturingInvoicePdfService();
        var email = new CapturingInvoiceEmailService();
        var service = new InvoiceDeliveryService(
            CreateReservationService([reservation], []),
            pdf,
            email,
            new TestAuthorizationService(true),
            NullLogger<InvoiceDeliveryService>.Instance);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.SendInvoiceAsync(reservation.Id, departureId, "client@example.com"));
        Assert.Null(pdf.Request);
        Assert.Null(email.SentInvoice);
    }

    private static IReservationService CreateReservationService(
        IReadOnlyList<ReservationListItem> reservations,
        IReadOnlyList<DepartureListItem> departures)
    {
        var proxy = DispatchProxy.Create<IReservationService, ReservationServiceProxy>();
        var implementation = (ReservationServiceProxy)(object)proxy;
        implementation.Reservations = reservations;
        implementation.Departures = departures;
        return proxy;
    }

    public class ReservationServiceProxy : DispatchProxy
    {
        public IReadOnlyList<ReservationListItem> Reservations { get; set; } = [];
        public IReadOnlyList<DepartureListItem> Departures { get; set; } = [];

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name switch
            {
                nameof(IReservationService.GetReservationsAsync) =>
                    Task.FromResult(Reservations),
                nameof(IReservationService.GetDeparturesAsync) =>
                    Task.FromResult(Departures),
                _ => throw new NotSupportedException($"Unexpected reservation service call: {targetMethod?.Name}")
            };
    }

    private sealed class CapturingInvoicePdfService : IInvoicePdfService
    {
        public InvoicePdfRequest? Request { get; private set; }

        public Task<byte[]> GenerateAsync(
            InvoicePdfRequest request,
            CancellationToken cancellationToken = default)
        {
            Request = request;
            return Task.FromResult("%PDF-test"u8.ToArray());
        }
    }

    private sealed class CapturingInvoiceEmailService : IInvoiceEmailService
    {
        public (string Recipient, string Number)? SentInvoice { get; private set; }

        public Task SendInvoiceAsync(
            string recipientEmail,
            string invoiceNumber,
            ReadOnlyMemory<byte> invoicePdf,
            CancellationToken cancellationToken = default)
        {
            SentInvoice = (recipientEmail, invoiceNumber);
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
