using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Extensions.Logging;

namespace IsshinAsshina.App;

internal sealed class RemoteIsshinServices :
    IFirstRunSetupService,
    IAuthService,
    IAccountManagementService,
    IFleetManagementService,
    ITravelClassManagementService,
    IDashboardService,
    IDailyAiReportService,
    ILoyaltyService,
    IAuditHistoryService,
    IReservationService,
    ITicketSignatureService,
    IInvoiceDeliveryService
{
    private readonly HttpClient _httpClient;
    private string? _accessToken;

    public RemoteIsshinServices(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public void EndRemoteSession()
    {
        var token = _accessToken;
        _accessToken = null;
        if (token is null)
        {
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        using var response = _httpClient.SendAsync(request, timeout.Token).GetAwaiter().GetResult();
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Le serveur n'a pas pu fermer la session (HTTP {(int)response.StatusCode}).",
                null,
                response.StatusCode);
        }
    }

    public async Task<bool> IsSetupRequiredAsync(CancellationToken cancellationToken = default) =>
        await GetAsync<bool>("api/setup/required", cancellationToken);

    public async Task<bool> CreateInitialAdministratorAsync(
        string username,
        string password,
        string email,
        CancellationToken cancellationToken = default) =>
        await PostAsync<SetupRequest, bool>(
            "api/setup",
            new SetupRequest(username, password, email),
            cancellationToken);

    public async Task<AuthenticationResult> AuthenticateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "api/auth/login",
            new LoginRequest(username, password),
            cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return AuthenticationResult.Failed;
        }

        await EnsureSuccessAsync(response, cancellationToken);
        var result = await response.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Le serveur a renvoyé une réponse de connexion vide.");
        _accessToken = result.AccessToken;
        return result.Authentication;
    }

    public async Task<bool> CreateAsync(
        string username,
        string password,
        string email,
        UserRole role,
        CancellationToken cancellationToken = default) =>
        await PostAsync<CreateAccountRequest, bool>(
            "api/accounts",
            new CreateAccountRequest(username, password, email, role),
            cancellationToken);

    public async Task<IReadOnlyList<ManagedAccount>> GetAccountsAsync(
        CancellationToken cancellationToken = default) =>
        await GetAsync<ManagedAccount[]>("api/accounts", cancellationToken);

    public async Task<bool> UpdateAsync(
        Guid accountId,
        string username,
        string? email,
        UserRole role,
        string? password,
        CancellationToken cancellationToken = default) =>
        await PutAsync<UpdateManagedAccountRequest, bool>(
            $"api/accounts/{accountId}",
            new UpdateManagedAccountRequest(username, email, role, password),
            cancellationToken);

    public async Task<bool> SetActiveAsync(
        Guid accountId,
        bool isActive,
        CancellationToken cancellationToken = default) =>
        await PutAsync<SetAccountActiveRequest, bool>(
            $"api/accounts/{accountId}/active",
            new SetAccountActiveRequest(isActive),
            cancellationToken);

    public async Task<bool> UpdateCurrentEmailAsync(
        string email,
        CancellationToken cancellationToken = default) =>
        await PostAsync<UpdateAccountEmailRequest, bool>(
            "api/accounts/email",
            new UpdateAccountEmailRequest(email),
            cancellationToken);

    public async Task<IReadOnlyList<BusListItem>> GetBusesAsync(CancellationToken cancellationToken = default) =>
        await GetAsync<BusListItem[]>("api/fleet/buses", cancellationToken);

    public async Task<IReadOnlyList<RouteListItem>> GetRoutesAsync(CancellationToken cancellationToken = default) =>
        await GetAsync<RouteListItem[]>("api/fleet/routes", cancellationToken);

    public async Task<IReadOnlyList<DepartureListItem>> GetDeparturesAsync(
        CancellationToken cancellationToken = default) =>
        await GetAsync<DepartureListItem[]>("api/fleet/departures", cancellationToken);

    public async Task<Guid> AddBusAsync(
        string registration,
        int seatCapacity,
        CancellationToken cancellationToken = default) =>
        await PostAsync<AddBusRequest, Guid>(
            "api/fleet/buses",
            new AddBusRequest(registration, seatCapacity),
            cancellationToken);

    public async Task SetBusStatusAsync(
        Guid busId,
        BusStatus status,
        CancellationToken cancellationToken = default) =>
        await PutAsync($"api/fleet/buses/{busId}/status", new BusStatusRequest(status), cancellationToken);

    public async Task SetBusMaintenanceDueAsync(
        Guid busId,
        DateTimeOffset? maintenanceDueAtUtc,
        CancellationToken cancellationToken = default) =>
        await PutAsync(
            $"api/fleet/buses/{busId}/maintenance",
            new MaintenanceRequest(maintenanceDueAtUtc),
            cancellationToken);

    public async Task DeleteBusAsync(Guid busId, CancellationToken cancellationToken = default) =>
        await DeleteAsync($"api/fleet/buses/{busId}", cancellationToken);

    public async Task<Guid> AddRouteAsync(
        string origin,
        string destination,
        int durationMinutes,
        CancellationToken cancellationToken = default,
        double? originLatitude = null,
        double? originLongitude = null,
        double? destinationLatitude = null,
        double? destinationLongitude = null) =>
        await PostAsync<AddRouteRequest, Guid>(
            "api/fleet/routes",
            new AddRouteRequest(
                origin,
                destination,
                durationMinutes,
                originLatitude,
                originLongitude,
                destinationLatitude,
                destinationLongitude),
            cancellationToken);

    public async Task UpdateRouteAsync(
        Guid routeId,
        string origin,
        string destination,
        int durationMinutes,
        CancellationToken cancellationToken = default,
        double? originLatitude = null,
        double? originLongitude = null,
        double? destinationLatitude = null,
        double? destinationLongitude = null) =>
        await PutAsync(
            $"api/fleet/routes/{routeId}",
            new UpdateRouteRequest(
                origin,
                destination,
                durationMinutes,
                originLatitude,
                originLongitude,
                destinationLatitude,
                destinationLongitude),
            cancellationToken);

    public async Task DeleteRouteAsync(Guid routeId, CancellationToken cancellationToken = default) =>
        await DeleteAsync($"api/fleet/routes/{routeId}", cancellationToken);

    public async Task<Guid> ScheduleDepartureAsync(
        Guid routeId,
        Guid busId,
        DateTimeOffset departureAt,
        CancellationToken cancellationToken = default) =>
        await PostAsync<ScheduleDepartureRequest, Guid>(
            "api/fleet/departures",
            new ScheduleDepartureRequest(routeId, busId, departureAt),
            cancellationToken);

    public async Task<IReadOnlyList<TravelClassListItem>> GetTravelClassesAsync(
        CancellationToken cancellationToken = default) =>
        await GetAsync<TravelClassListItem[]>("api/classes", cancellationToken);

    public async Task<Guid> AddTravelClassAsync(
        string name,
        decimal baseFare,
        CancellationToken cancellationToken = default,
        TicketCategory category = TicketCategory.Standard,
        int includedBaggageKg = 0,
        int? promotionDiscountPercent = null,
        DateTimeOffset? promotionStartsAtUtc = null,
        DateTimeOffset? promotionEndsAtUtc = null) =>
        await PostAsync<AddTravelClassRequest, Guid>(
            "api/classes",
            new AddTravelClassRequest(
                name,
                baseFare,
                category,
                includedBaggageKg,
                promotionDiscountPercent,
                promotionStartsAtUtc,
                promotionEndsAtUtc),
            cancellationToken);

    public async Task UpdateTravelClassAsync(
        Guid travelClassId,
        string name,
        decimal baseFare,
        CancellationToken cancellationToken = default,
        TicketCategory category = TicketCategory.Standard,
        int includedBaggageKg = 0,
        int? promotionDiscountPercent = null,
        DateTimeOffset? promotionStartsAtUtc = null,
        DateTimeOffset? promotionEndsAtUtc = null) =>
        await PutAsync(
            $"api/classes/{travelClassId}",
            new UpdateTravelClassRequest(
                name,
                baseFare,
                category,
                includedBaggageKg,
                promotionDiscountPercent,
                promotionStartsAtUtc,
                promotionEndsAtUtc),
            cancellationToken);

    public async Task DeleteTravelClassAsync(
        Guid travelClassId,
        CancellationToken cancellationToken = default) =>
        await DeleteAsync($"api/classes/{travelClassId}", cancellationToken);

    public async Task<DashboardSnapshot> GetSnapshotAsync(
        int periodDays,
        Guid? routeId = null,
        CancellationToken cancellationToken = default)
    {
        var path = $"api/dashboard/{periodDays}";
        if (routeId is { } id)
        {
            path += $"?routeId={id}";
        }

        return await GetAsync<DashboardSnapshot>(path, cancellationToken);
    }

    public async Task<DailyAiReport?> GetLatestAsync(CancellationToken cancellationToken = default) =>
        await GetAsync<DailyAiReport?>("api/reports/daily/latest", cancellationToken);

    public async Task<DailyAiReport?> GenerateYesterdayAsync(CancellationToken cancellationToken = default) =>
        await PostAsync<object, DailyAiReport?>("api/reports/daily/generate", new { }, cancellationToken);

    public async Task<PassengerLoyaltyProfile> GetProfileAsync(
        string passengerName,
        CancellationToken cancellationToken = default) =>
        await GetAsync<PassengerLoyaltyProfile>(
            $"api/loyalty?passengerName={Uri.EscapeDataString(passengerName)}",
            cancellationToken);

    public async Task<IReadOnlyList<AuditHistoryItem>> GetRecentEntriesAsync(
        int limit = 100,
        CancellationToken cancellationToken = default) =>
        await GetAsync<AuditHistoryItem[]>($"api/audit/recent?limit={limit}", cancellationToken);

    public async Task<IReadOnlyList<string>> GetAvailableSeatNumbersAsync(
        Guid departureId,
        CancellationToken cancellationToken = default) =>
        await GetAsync<string[]>($"api/reservations/departures/{departureId}/seats", cancellationToken);

    public async Task<IReadOnlyList<ReservationListItem>> GetReservationsAsync(
        Guid departureId,
        CancellationToken cancellationToken = default) =>
        await GetAsync<ReservationListItem[]>($"api/reservations/departures/{departureId}", cancellationToken);

    public async Task<IReadOnlyList<DepartureManifestItem>> GetDepartureManifestAsync(
        Guid departureId,
        CancellationToken cancellationToken = default) =>
        await GetAsync<DepartureManifestItem[]>(
            $"api/reservations/departures/{departureId}/manifest",
            cancellationToken);

    public async Task<IReadOnlyList<PassengerHistoryItem>> SearchPassengerHistoryAsync(
        string passengerName,
        CancellationToken cancellationToken = default) =>
        await GetAsync<PassengerHistoryItem[]>(
            $"api/reservations/passenger-history?passengerName={Uri.EscapeDataString(passengerName)}",
            cancellationToken);

    public async Task<IReadOnlyList<DepartureNotification>> GetUpcomingDepartureNotificationsAsync(
        CancellationToken cancellationToken = default) =>
        await GetAsync<DepartureNotification[]>("api/reservations/departure-notifications", cancellationToken);

    public async Task<IReadOnlyList<DepartureWaitlistItem>> GetWaitlistAsync(
        Guid departureId,
        CancellationToken cancellationToken = default) =>
        await GetAsync<DepartureWaitlistItem[]>(
            $"api/reservations/departures/{departureId}/waitlist",
            cancellationToken);

    public async Task<IReadOnlyList<TravelClassListItem>> GetTravelClassesForSaleAsync(
        CancellationToken cancellationToken = default) =>
        await GetAsync<TravelClassListItem[]>("api/reservations/classes", cancellationToken);

    public async Task<Guid> ReserveAsync(
        Guid departureId,
        string seatNumber,
        string passengerName,
        CancellationToken cancellationToken = default) =>
        await PostAsync<ReserveRequest, Guid>(
            "api/reservations",
            new ReserveRequest(departureId, seatNumber, passengerName, null),
            cancellationToken);

    public async Task<Guid> JoinWaitlistAsync(
        Guid departureId,
        string passengerName,
        Guid travelClassId,
        CancellationToken cancellationToken = default) =>
        await PostAsync<JoinWaitlistRequest, Guid>(
            "api/reservations/waitlist",
            new JoinWaitlistRequest(departureId, passengerName, travelClassId),
            cancellationToken);

    public async Task<Guid> ReserveAsync(
        Guid departureId,
        string seatNumber,
        string passengerName,
        Guid travelClassId,
        CancellationToken cancellationToken = default) =>
        await PostAsync<ReserveRequest, Guid>(
            "api/reservations",
            new ReserveRequest(departureId, seatNumber, passengerName, travelClassId),
            cancellationToken);

    public async Task MarkPaidAsync(Guid reservationId, CancellationToken cancellationToken = default) =>
        await PutAsync($"api/reservations/{reservationId}/paid", new { }, cancellationToken);

    public async Task RecordPaymentAsync(
        Guid reservationId,
        decimal amount,
        PaymentMethod method,
        CancellationToken cancellationToken = default) =>
        await PostWithoutResponseAsync(
            $"api/reservations/{reservationId}/payments",
            new RecordPaymentRequest(amount, method),
            cancellationToken);

    public async Task CancelAsync(Guid reservationId, CancellationToken cancellationToken = default) =>
        await PutAsync($"api/reservations/{reservationId}/cancel", new { }, cancellationToken);

    public async Task RefundAsync(Guid reservationId, CancellationToken cancellationToken = default) =>
        await PutAsync($"api/reservations/{reservationId}/refund", new { }, cancellationToken);

    public async Task RefundAsync(
        Guid reservationId,
        decimal amount,
        CancellationToken cancellationToken = default) =>
        await PostWithoutResponseAsync(
            $"api/reservations/{reservationId}/refunds",
            new RefundRequest(amount),
            cancellationToken);

    public async Task MarkBoardedAsync(Guid reservationId, CancellationToken cancellationToken = default) =>
        await PutAsync($"api/reservations/{reservationId}/boarded", new { }, cancellationToken);

    public async Task<string> ValidateAndBoardTicketAsync(
        string signedTicketCode,
        CancellationToken cancellationToken = default) =>
        await PostAsync<TicketCodeRequest, string>(
            "api/reservations/validate-ticket",
            new TicketCodeRequest(signedTicketCode),
            cancellationToken);

    public Task<string> CreateSignatureAsync(
        string payload,
        CancellationToken cancellationToken = default) =>
        PostAsync<TicketPayloadRequest, string>(
            "api/tickets/sign",
            new TicketPayloadRequest(payload),
            cancellationToken);

    public Task<bool> VerifySignatureAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken = default) =>
        PostAsync<TicketSignatureRequest, bool>(
            "api/tickets/verify",
            new TicketSignatureRequest(payload, signature),
            cancellationToken);

    public Task<InvoiceDeliveryResult> SendInvoiceAsync(
        Guid reservationId,
        Guid departureId,
        string recipientEmail,
        CancellationToken cancellationToken = default) =>
        PostAsync<SendInvoiceRequest, InvoiceDeliveryResult>(
            $"api/reservations/{reservationId}/invoice",
            new SendInvoiceRequest(departureId, recipientEmail),
            cancellationToken);

    private async Task<TResponse> GetAsync<TResponse>(string path, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, path);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Le serveur a renvoyé une réponse vide.");
    }

    private async Task<TResponse> PostAsync<TRequest, TResponse>(
        string path,
        TRequest value,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, path);
        request.Content = JsonContent.Create(value);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Le serveur a renvoyé une réponse vide.");
    }

    private async Task PostWithoutResponseAsync<TRequest>(
        string path,
        TRequest value,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, path);
        request.Content = JsonContent.Create(value);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task PutAsync<TRequest>(string path, TRequest value, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Put, path);
        request.Content = JsonContent.Create(value);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task<TResponse> PutAsync<TRequest, TResponse>(
        string path,
        TRequest value,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Put, path);
        request.Content = JsonContent.Create(value);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Le serveur a renvoyé une réponse vide.");
    }

    private async Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Delete, path);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        if (_accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        }

        return request;
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = await response.Content.ReadAsStringAsync(cancellationToken);
        var serverMessage = TryGetErrorMessage(message);
        throw new HttpRequestException(
            serverMessage ?? $"Le serveur Isshin a répondu avec le statut {(int)response.StatusCode}.",
            null,
            response.StatusCode);
    }

    private static string? TryGetErrorMessage(string content)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            return document.RootElement.TryGetProperty("error", out var error)
                ? error.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record SetupRequest(string Username, string Password, string Email);
    private sealed record LoginRequest(string Username, string Password);
    private sealed record LoginResponse(AuthenticationResult Authentication, string AccessToken);
    private sealed record CreateAccountRequest(string Username, string Password, string Email, UserRole Role);
    private sealed record UpdateAccountEmailRequest(string Email);
    private sealed record UpdateManagedAccountRequest(
        string Username,
        string? Email,
        UserRole Role,
        string? Password);
    private sealed record SetAccountActiveRequest(bool IsActive);
    private sealed record SendInvoiceRequest(Guid DepartureId, string RecipientEmail);
    private sealed record AddBusRequest(string Registration, int SeatCapacity);
    private sealed record BusStatusRequest(BusStatus Status);
    private sealed record MaintenanceRequest(DateTimeOffset? MaintenanceDueAtUtc);
    private sealed record AddRouteRequest(
        string Origin,
        string Destination,
        int DurationMinutes,
        double? OriginLatitude,
        double? OriginLongitude,
        double? DestinationLatitude,
        double? DestinationLongitude);
    private sealed record UpdateRouteRequest(
        string Origin,
        string Destination,
        int DurationMinutes,
        double? OriginLatitude,
        double? OriginLongitude,
        double? DestinationLatitude,
        double? DestinationLongitude);
    private sealed record ScheduleDepartureRequest(Guid RouteId, Guid BusId, DateTimeOffset DepartureAt);
    private sealed record AddTravelClassRequest(
        string Name,
        decimal BaseFare,
        TicketCategory Category,
        int IncludedBaggageKg,
        int? PromotionDiscountPercent,
        DateTimeOffset? PromotionStartsAtUtc,
        DateTimeOffset? PromotionEndsAtUtc);
    private sealed record UpdateTravelClassRequest(
        string Name,
        decimal BaseFare,
        TicketCategory Category,
        int IncludedBaggageKg,
        int? PromotionDiscountPercent,
        DateTimeOffset? PromotionStartsAtUtc,
        DateTimeOffset? PromotionEndsAtUtc);
    private sealed record ReserveRequest(
        Guid DepartureId,
        string SeatNumber,
        string PassengerName,
        Guid? TravelClassId);
    private sealed record JoinWaitlistRequest(Guid DepartureId, string PassengerName, Guid TravelClassId);
    private sealed record RecordPaymentRequest(decimal Amount, PaymentMethod Method);
    private sealed record RefundRequest(decimal Amount);
    private sealed record TicketCodeRequest(string Code);
    private sealed record TicketPayloadRequest(string Payload);
    private sealed record TicketSignatureRequest(string Payload, string Signature);
}

internal sealed class RemoteUserSessionService(
    TimeProvider timeProvider,
    RemoteIsshinServices remoteServices,
    ILogger<RemoteUserSessionService> logger) : IUserSessionService
{
    private readonly UserSessionService _localSession = new(timeProvider);

    public UserSession? Current => _localSession.Current;

    public void Start(AuthenticationResult authenticationResult) => _localSession.Start(authenticationResult);

    public void RecordActivity() => _localSession.RecordActivity();

    public void End()
    {
        _localSession.End();
        try
        {
            remoteServices.EndRemoteSession();
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Le jeton de session distant expirera automatiquement.");
        }
        catch (OperationCanceledException exception)
        {
            logger.LogWarning(exception, "La fermeture distante de session a dépassé le délai.");
        }
    }

    public void RevokeUserSessions(Guid userId)
    {
        if (_localSession.Current?.UserId == userId)
        {
            _localSession.End();
        }
    }
}
