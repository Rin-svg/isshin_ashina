using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IReservationService
{
    Task<IReadOnlyList<DepartureListItem>> GetDeparturesAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetAvailableSeatNumbersAsync(
        Guid departureId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReservationListItem>> GetReservationsAsync(
        Guid departureId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PassengerHistoryItem>> SearchPassengerHistoryAsync(
        string passengerName,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DepartureNotification>> GetUpcomingDepartureNotificationsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TravelClassListItem>> GetTravelClassesForSaleAsync(
        CancellationToken cancellationToken = default);

    Task<Guid> ReserveAsync(
        Guid departureId,
        string seatNumber,
        string passengerName,
        CancellationToken cancellationToken = default);

    Task<Guid> ReserveAsync(
        Guid departureId,
        string seatNumber,
        string passengerName,
        Guid travelClassId,
        CancellationToken cancellationToken = default);

    Task MarkPaidAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default);

    Task CancelAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default);

    Task RefundAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default);

    Task MarkBoardedAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default);

    Task<string> ValidateAndBoardTicketAsync(
        string signedTicketCode,
        CancellationToken cancellationToken = default);
}
