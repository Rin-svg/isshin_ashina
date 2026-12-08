using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using System.IO;
using System.Net.Sockets;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;

namespace IsshinAsshina.Infrastructure.Invoices;

public sealed class InvoiceDeliveryService(
    IReservationService reservationService,
    IInvoicePdfService invoicePdfService,
    IBilletPdfService billetPdfService,
    IInvoiceEmailService invoiceEmailService,
    IAuthorizationService authorizationService,
    ILogger<InvoiceDeliveryService> logger) : IInvoiceDeliveryService
{
    public async Task<InvoiceDeliveryResult> SendInvoiceAsync(
        Guid reservationId,
        Guid departureId,
        string recipientEmail,
        CancellationToken cancellationToken = default)
    {
        authorizationService.RequireRole(UserRole.Administrator, UserRole.Cashier);

        var reservation = (await reservationService.GetReservationsAsync(departureId, cancellationToken))
            .SingleOrDefault(item => item.Id == reservationId)
            ?? throw new KeyNotFoundException("La réservation sélectionnée est introuvable.");
        if (reservation.Status is not (ReservationStatus.Paid or ReservationStatus.Boarded))
        {
            throw new InvalidOperationException("La facture ne peut être envoyée qu'après le paiement.");
        }

        var departure = (await reservationService.GetDeparturesAsync(cancellationToken))
            .SingleOrDefault(item => item.Id == departureId)
            ?? throw new KeyNotFoundException("Le départ associé à la réservation est introuvable.");

        var invoiceNumber = $"FACT-{reservation.Id:N}".ToUpperInvariant();
        var invoicePdf = await invoicePdfService.GenerateAsync(
            new InvoicePdfRequest(
                invoiceNumber,
                DateTimeOffset.UtcNow,
                reservation.PassengerName,
                departure.Origin,
                departure.Destination,
                departure.BusRegistration,
                reservation.SeatNumber,
                reservation.TravelClassName,
                reservation.TicketCategory,
                reservation.IncludedBaggageKg,
                reservation.FareAmount),
            cancellationToken);
        var ticketNumber = $"ISS-{reservation.Id.ToString("N")[..12].ToUpperInvariant()}";
        var ticketPdf = await billetPdfService.GeneratePdfAsync(
            new TicketPdfRequest(
                reservation.Id,
                reservation.PassengerName,
                departure.Origin,
                departure.Destination,
                departure.BusRegistration,
                reservation.SeatNumber,
                departure.DepartureAt,
                departure.ArrivalAt,
                reservation.FareAmount,
                ticketNumber,
                reservation.TravelClassName,
                reservation.IncludedBaggageKg),
            cancellationToken);
        try
        {
            await invoiceEmailService.SendInvoiceAsync(
                recipientEmail,
                invoiceNumber,
                invoicePdf,
                ticketPdf,
                cancellationToken);
        }
        catch (Exception exception) when (
            exception is AuthenticationException
                or SmtpCommandException
                or SmtpProtocolException
                or IOException
                or SocketException)
        {
            logger.LogError(exception, "L'envoi SMTP de la facture {InvoiceNumber} a échoué.", invoiceNumber);
            throw new InvalidOperationException(
                "Le serveur SMTP n'a pas pu envoyer la facture. Vérifiez l'hôte, le port, l'authentification et l'autorisation d'envoi.",
                exception);
        }

        return new InvoiceDeliveryResult(invoiceNumber, invoicePdf);
    }
}
