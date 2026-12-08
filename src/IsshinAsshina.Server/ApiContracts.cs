using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Server;

public sealed record LoginRequest(string Username, string Password);
public sealed record LoginResponse(AuthenticationResult Authentication, string AccessToken);
public sealed record SetupRequest(string Username, string Password, string Email);
public sealed record CreateAccountRequest(string Username, string Password, string Email, UserRole Role);
public sealed record UpdateManagedAccountRequest(string Username, string? Email, UserRole Role, string? Password);
public sealed record SetAccountActiveRequest(bool IsActive);
public sealed record AddBusRequest(string Registration, int SeatCapacity);
public sealed record BusStatusRequest(BusStatus Status);
public sealed record MaintenanceRequest(DateTimeOffset? MaintenanceDueAtUtc);
public sealed record AddRouteRequest(
    string Origin,
    string Destination,
    int DurationMinutes,
    double? OriginLatitude,
    double? OriginLongitude,
    double? DestinationLatitude,
    double? DestinationLongitude);
public sealed record UpdateRouteRequest(
    string Origin,
    string Destination,
    int DurationMinutes,
    double? OriginLatitude,
    double? OriginLongitude,
    double? DestinationLatitude,
    double? DestinationLongitude);
public sealed record ScheduleDepartureRequest(Guid RouteId, Guid BusId, DateTimeOffset DepartureAt);
public sealed record AddTravelClassRequest(
    string Name,
    decimal BaseFare,
    TicketCategory Category,
    int IncludedBaggageKg,
    int? PromotionDiscountPercent = null,
    DateTimeOffset? PromotionStartsAtUtc = null,
    DateTimeOffset? PromotionEndsAtUtc = null);
public sealed record UpdateTravelClassRequest(
    string Name,
    decimal BaseFare,
    TicketCategory Category,
    int IncludedBaggageKg,
    int? PromotionDiscountPercent = null,
    DateTimeOffset? PromotionStartsAtUtc = null,
    DateTimeOffset? PromotionEndsAtUtc = null);
public sealed record ReserveRequest(
    Guid DepartureId,
    string SeatNumber,
    string PassengerName,
    Guid? TravelClassId);
public sealed record JoinWaitlistRequest(Guid DepartureId, string PassengerName, Guid TravelClassId);
public sealed record RecordPaymentRequest(decimal Amount, PaymentMethod Method);
public sealed record RefundRequest(decimal Amount);
