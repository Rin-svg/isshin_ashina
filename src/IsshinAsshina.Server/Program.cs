using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Invoices;
using IsshinAsshina.Infrastructure.Reports;
using IsshinAsshina.Infrastructure.Security;
using IsshinAsshina.Infrastructure.Tickets;
using IsshinAsshina.Server;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);
var connectionString = Environment.GetEnvironmentVariable("ISSHIN_DB_CONNECTION");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("La variable ISSHIN_DB_CONNECTION doit contenir la connexion MariaDB.");
}

var dataDirectory = Environment.GetEnvironmentVariable("ISSHIN_DATA_DIRECTORY");
if (string.IsNullOrWhiteSpace(dataDirectory))
{
    dataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "IsshinAsshina",
        "Server");
}

Directory.CreateDirectory(dataDirectory);

var listenUrl = Environment.GetEnvironmentVariable("ISSHIN_API_LISTEN_URL") ?? "http://127.0.0.1:5080";
if (!Uri.TryCreate(listenUrl, UriKind.Absolute, out var listenAddress)
    || listenAddress.Scheme is not ("http" or "https")
    || (listenAddress.Scheme == "http" && !listenAddress.IsLoopback))
{
    throw new InvalidOperationException(
        "L'API doit écouter en HTTPS pour être accessible sur le réseau. HTTP est limité à localhost.");
}

builder.WebHost.UseUrls(listenUrl);
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ApiSessionStore>();
builder.Services.AddScoped<IUserSessionService, RequestUserSessionService>();
builder.Services.AddDbContext<IsshinDbContext>(options => options.UseMySQL(connectionString));
builder.Services.AddSingleton<IPassengerDataProtector>(_ =>
    new DpapiPassengerDataProtector(Path.Combine(dataDirectory, "passenger-data-key.bin")));
builder.Services.AddSingleton<IAuditIntegrityKey>(_ =>
    new DpapiAuditIntegrityKey(Path.Combine(dataDirectory, "audit-integrity-key.bin")));
builder.Services.AddScoped<DatabaseInitializer>();
builder.Services.AddScoped<IAuditTrail, AuditTrailService>();
builder.Services.AddScoped<IAuditHistoryService, AuditTrailService>();
builder.Services.AddScoped<IFirstRunSetupService, FirstRunSetupService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddScoped<IAccountManagementService, AccountManagementService>();
builder.Services.AddScoped<IAuthorizationService, AuthorizationService>();
builder.Services.AddScoped<IFleetManagementService, FleetManagementService>();
builder.Services.AddScoped<ITravelClassManagementService, TravelClassManagementService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddSingleton<IAgencyAssistant, OllamaAgencyAssistant>();
builder.Services.AddScoped<DailyAiReportGenerator>();
builder.Services.AddScoped<SmtpEmailSettings>(_ => SmtpEmailSettings.FromEnvironment());
builder.Services.AddSingleton<IDailyAiReportEmailTransport, MailKitDailyAiReportEmailTransport>();
builder.Services.AddScoped<DailyAiReportEmailService>();
builder.Services.AddScoped<IDailyAiReportService, DailyAiReportService>();
builder.Services.AddHostedService<DailyAiReportBackgroundService>();
builder.Services.AddScoped<IInvoicePdfService, InvoicePdfService>();
builder.Services.AddScoped<IBilletPdfService, BilletPdfService>();
builder.Services.AddSingleton<IInvoiceEmailTransport, MailKitInvoiceEmailTransport>();
builder.Services.AddScoped<IInvoiceEmailService>(provider => new InvoiceEmailService(
    provider.GetRequiredService<SmtpEmailSettings>(),
    provider.GetRequiredService<IInvoiceEmailTransport>(),
    provider.GetRequiredService<IAuthorizationService>()));
builder.Services.AddScoped<IInvoiceDeliveryService, InvoiceDeliveryService>();
builder.Services.AddScoped<ILoyaltyService, LoyaltyService>();
builder.Services.AddScoped<IReservationService, ReservationService>();
builder.Services.AddScoped<ITicketSignatureService>(_ =>
    new DpapiTicketSignatureService(Path.Combine(dataDirectory, "ticket-signing-key.bin")));

var app = builder.Build();
app.Use(async (context, next) =>
{
    var logger = context.RequestServices
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("IsshinAsshina.Server.Api");
    try
    {
        await next();
    }
    catch (UnauthorizedAccessException)
    {
        logger.LogWarning("API access denied for {Method} {Path}.", context.Request.Method, context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "Authentification ou autorisation requise." });
    }
    catch (KeyNotFoundException exception)
    {
        logger.LogInformation("API resource not found for {Method} {Path}.", context.Request.Method, context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        await context.Response.WriteAsJsonAsync(new { error = exception.Message });
    }
    catch (ArgumentException exception)
    {
        logger.LogInformation("API request rejected for {Method} {Path}.", context.Request.Method, context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error = exception.Message });
    }
    catch (InvalidOperationException exception)
    {
        logger.LogWarning("API operation rejected for {Method} {Path}.", context.Request.Method, context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        await context.Response.WriteAsJsonAsync(new { error = exception.Message });
    }
});

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/api/setup/required", async (IFirstRunSetupService service, CancellationToken ct) =>
    Results.Ok(await service.IsSetupRequiredAsync(ct)));
app.MapPost("/api/setup", async (
    HttpContext context,
    SetupRequest request,
    IFirstRunSetupService service,
    ILoggerFactory loggerFactory,
    CancellationToken ct) =>
{
    if (!InitialSetupAccessPolicy.IsAllowed(context.Connection.RemoteIpAddress))
    {
        var logger = loggerFactory.CreateLogger("IsshinAsshina.Server.InitialSetup");
        logger.LogWarning("Initial administrator setup denied for a non-local request.");
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(
            new { error = "La création initiale doit être effectuée depuis le serveur." },
            ct);
        return;
    }

    await context.Response.WriteAsJsonAsync(await service.CreateInitialAdministratorAsync(
        request.Username,
        request.Password,
        request.Email,
        ct), ct);
});

app.MapPost("/api/auth/login", async (
    LoginRequest request,
    IAuthService service,
    ApiSessionStore sessions,
    CancellationToken ct) =>
{
    var authentication = await service.AuthenticateAsync(request.Username, request.Password, ct);
    return authentication.IsAuthenticated
        ? Results.Ok(new LoginResponse(authentication, sessions.Create(authentication)))
        : Results.Unauthorized();
});
app.MapPost("/api/auth/logout", (HttpContext context, ApiSessionStore sessions) =>
{
    var token = context.Request.Headers.Authorization.ToString();
    sessions.Revoke(token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? token[7..].Trim() : null);
    return Results.NoContent();
});
app.MapPost("/api/accounts", async (
    CreateAccountRequest request,
    IAccountManagementService service,
    CancellationToken ct) =>
    Results.Ok(await service.CreateAsync(
        request.Username,
        request.Password,
        request.Email,
        request.Role,
        ct)));
app.MapGet("/api/accounts", async (
    IAccountManagementService service,
    CancellationToken ct) =>
    Results.Ok(await service.GetAccountsAsync(ct)));
app.MapPut("/api/accounts/{accountId:guid}", async (
    Guid accountId,
    UpdateManagedAccountRequest request,
    IAccountManagementService service,
    CancellationToken ct) =>
    Results.Ok(await service.UpdateAsync(
        accountId,
        request.Username,
        request.Email,
        request.Role,
        request.Password,
        ct)));
app.MapPut("/api/accounts/{accountId:guid}/active", async (
    Guid accountId,
    SetAccountActiveRequest request,
    IAccountManagementService service,
    CancellationToken ct) =>
    Results.Ok(await service.SetActiveAsync(accountId, request.IsActive, ct)));
app.MapPost("/api/accounts/email", async (
    UpdateAccountEmailRequest request,
    IAccountManagementService service,
    CancellationToken ct) =>
    Results.Ok(await service.UpdateCurrentEmailAsync(request.Email, ct)));

var fleet = app.MapGroup("/api/fleet");
fleet.MapGet("/buses", async (IFleetManagementService service, CancellationToken ct) =>
    Results.Ok(await service.GetBusesAsync(ct)));
fleet.MapGet("/routes", async (IFleetManagementService service, CancellationToken ct) =>
    Results.Ok(await service.GetRoutesAsync(ct)));
fleet.MapGet("/departures", async (IFleetManagementService service, CancellationToken ct) =>
    Results.Ok(await service.GetDeparturesAsync(ct)));
fleet.MapPost("/buses", async (AddBusRequest request, IFleetManagementService service, CancellationToken ct) =>
    Results.Ok(await service.AddBusAsync(request.Registration, request.SeatCapacity, ct)));
fleet.MapPut("/buses/{id:guid}/status", async (
    Guid id,
    BusStatusRequest request,
    IFleetManagementService service,
    CancellationToken ct) =>
{
    await service.SetBusStatusAsync(id, request.Status, ct);
    return Results.NoContent();
});
fleet.MapPut("/buses/{id:guid}/maintenance", async (
    Guid id,
    MaintenanceRequest request,
    IFleetManagementService service,
    CancellationToken ct) =>
{
    await service.SetBusMaintenanceDueAsync(id, request.MaintenanceDueAtUtc, ct);
    return Results.NoContent();
});
fleet.MapDelete("/buses/{id:guid}", async (
    Guid id,
    IFleetManagementService service,
    CancellationToken ct) =>
{
    await service.DeleteBusAsync(id, ct);
    return Results.NoContent();
});
fleet.MapPost("/routes", async (
    AddRouteRequest request,
    IFleetManagementService service,
    CancellationToken ct) =>
    Results.Ok(await service.AddRouteAsync(
        request.Origin,
        request.Destination,
        request.DurationMinutes,
        ct,
        request.OriginLatitude,
        request.OriginLongitude,
        request.DestinationLatitude,
        request.DestinationLongitude)));
fleet.MapPut("/routes/{id:guid}", async (
    Guid id,
    UpdateRouteRequest request,
    IFleetManagementService service,
    CancellationToken ct) =>
{
    await service.UpdateRouteAsync(
        id,
        request.Origin,
        request.Destination,
        request.DurationMinutes,
        ct,
        request.OriginLatitude,
        request.OriginLongitude,
        request.DestinationLatitude,
        request.DestinationLongitude);
    return Results.NoContent();
});
fleet.MapDelete("/routes/{id:guid}", async (
    Guid id,
    IFleetManagementService service,
    CancellationToken ct) =>
{
    await service.DeleteRouteAsync(id, ct);
    return Results.NoContent();
});
fleet.MapPost("/departures", async (
    ScheduleDepartureRequest request,
    IFleetManagementService service,
    CancellationToken ct) =>
    Results.Ok(await service.ScheduleDepartureAsync(request.RouteId, request.BusId, request.DepartureAt, ct)));

var classes = app.MapGroup("/api/classes");
classes.MapGet("/", async (ITravelClassManagementService service, CancellationToken ct) =>
    Results.Ok(await service.GetTravelClassesAsync(ct)));
classes.MapPost("/", async (
    AddTravelClassRequest request,
    ITravelClassManagementService service,
    CancellationToken ct) =>
    Results.Ok(await service.AddTravelClassAsync(
        request.Name,
        request.BaseFare,
        ct,
        request.Category,
        request.IncludedBaggageKg,
        request.PromotionDiscountPercent,
        request.PromotionStartsAtUtc,
        request.PromotionEndsAtUtc)));
classes.MapPut("/{id:guid}", async (
    Guid id,
    UpdateTravelClassRequest request,
    ITravelClassManagementService service,
    CancellationToken ct) =>
{
    await service.UpdateTravelClassAsync(
        id,
        request.Name,
        request.BaseFare,
        ct,
        request.Category,
        request.IncludedBaggageKg,
        request.PromotionDiscountPercent,
        request.PromotionStartsAtUtc,
        request.PromotionEndsAtUtc);
    return Results.NoContent();
});
classes.MapDelete("/{id:guid}", async (
    Guid id,
    ITravelClassManagementService service,
    CancellationToken ct) =>
{
    await service.DeleteTravelClassAsync(id, ct);
    return Results.NoContent();
});

app.MapGet("/api/dashboard/{periodDays:int}", async (
    int periodDays,
    Guid? routeId,
    IDashboardService service,
    CancellationToken ct) =>
    Results.Ok(await service.GetSnapshotAsync(periodDays, routeId, ct)));
app.MapGet("/api/reports/daily/latest", async (
    IDailyAiReportService service,
    CancellationToken ct) =>
    Results.Ok(await service.GetLatestAsync(ct)));
app.MapPost("/api/reports/daily/generate", async (
    IDailyAiReportService service,
    CancellationToken ct) =>
    Results.Ok(await service.GenerateYesterdayAsync(ct)));
app.MapGet("/api/loyalty", async (
    string passengerName,
    ILoyaltyService service,
    CancellationToken ct) =>
    Results.Ok(await service.GetProfileAsync(passengerName, ct)));
app.MapGet("/api/audit/recent", async (
    int? limit,
    IAuditHistoryService service,
    CancellationToken ct) =>
    Results.Ok(await service.GetRecentEntriesAsync(limit ?? 100, ct)));

var reservations = app.MapGroup("/api/reservations");
reservations.MapGet("/departures", async (IReservationService service, CancellationToken ct) =>
    Results.Ok(await service.GetDeparturesAsync(ct)));
reservations.MapGet("/departures/{id:guid}/seats", async (
    Guid id,
    IReservationService service,
    CancellationToken ct) =>
    Results.Ok(await service.GetAvailableSeatNumbersAsync(id, ct)));
reservations.MapGet("/departures/{id:guid}", async (
    Guid id,
    IReservationService service,
    CancellationToken ct) =>
    Results.Ok(await service.GetReservationsAsync(id, ct)));
reservations.MapPost("/{id:guid}/invoice", async (
    Guid id,
    SendInvoiceRequest request,
    IInvoiceDeliveryService service,
    CancellationToken ct) =>
    Results.Ok(await service.SendInvoiceAsync(
        id,
        request.DepartureId,
        request.RecipientEmail,
        ct)));
reservations.MapGet("/departures/{id:guid}/manifest", async (
    Guid id,
    IReservationService service,
    CancellationToken ct) =>
    Results.Ok(await service.GetDepartureManifestAsync(id, ct)));
reservations.MapGet("/passenger-history", async (
    string passengerName,
    IReservationService service,
    CancellationToken ct) =>
    Results.Ok(await service.SearchPassengerHistoryAsync(passengerName, ct)));
reservations.MapGet("/departure-notifications", async (
    IReservationService service,
    CancellationToken ct) =>
    Results.Ok(await service.GetUpcomingDepartureNotificationsAsync(ct)));
reservations.MapGet("/departures/{id:guid}/waitlist", async (
    Guid id,
    IReservationService service,
    CancellationToken ct) =>
    Results.Ok(await service.GetWaitlistAsync(id, ct)));
reservations.MapGet("/classes", async (IReservationService service, CancellationToken ct) =>
    Results.Ok(await service.GetTravelClassesForSaleAsync(ct)));
reservations.MapPost("/", async (
    ReserveRequest request,
    IReservationService service,
    CancellationToken ct) =>
{
    var id = request.TravelClassId is { } classId
        ? await service.ReserveAsync(
            request.DepartureId,
            request.SeatNumber,
            request.PassengerName,
            classId,
            ct)
        : await service.ReserveAsync(
            request.DepartureId,
            request.SeatNumber,
            request.PassengerName,
            ct);
    return Results.Ok(id);
});
reservations.MapPost("/waitlist", async (
    JoinWaitlistRequest request,
    IReservationService service,
    CancellationToken ct) =>
    Results.Ok(await service.JoinWaitlistAsync(
        request.DepartureId,
        request.PassengerName,
        request.TravelClassId,
        ct)));
reservations.MapPut("/{id:guid}/paid", async (
    Guid id,
    IReservationService service,
    CancellationToken ct) =>
{
    await service.MarkPaidAsync(id, ct);
    return Results.NoContent();
});
reservations.MapPost("/{id:guid}/payments", async (
    Guid id,
    RecordPaymentRequest request,
    IReservationService service,
    CancellationToken ct) =>
{
    await service.RecordPaymentAsync(id, request.Amount, request.Method, ct);
    return Results.NoContent();
});
reservations.MapPut("/{id:guid}/cancel", async (
    Guid id,
    IReservationService service,
    CancellationToken ct) =>
{
    await service.CancelAsync(id, ct);
    return Results.NoContent();
});
reservations.MapPut("/{id:guid}/refund", async (
    Guid id,
    IReservationService service,
    CancellationToken ct) =>
{
    await service.RefundAsync(id, ct);
    return Results.NoContent();
});
reservations.MapPost("/{id:guid}/refunds", async (
    Guid id,
    RefundRequest request,
    IReservationService service,
    CancellationToken ct) =>
{
    await service.RefundAsync(id, request.Amount, ct);
    return Results.NoContent();
});
reservations.MapPut("/{id:guid}/boarded", async (
    Guid id,
    IReservationService service,
    CancellationToken ct) =>
{
    await service.MarkBoardedAsync(id, ct);
    return Results.NoContent();
});
reservations.MapPost("/validate-ticket", async (
    TicketCodeRequest request,
    IReservationService service,
    CancellationToken ct) =>
    Results.Ok(await service.ValidateAndBoardTicketAsync(request.Code, ct)));
app.MapPost("/api/tickets/sign", async (
    TicketPayloadRequest request,
    ITicketSignatureService service,
    IAuthorizationService authorization,
    CancellationToken ct) =>
{
    authorization.RequireRole(UserRole.Administrator, UserRole.Cashier);
    return Results.Ok(await service.CreateSignatureAsync(request.Payload, ct));
});
app.MapPost("/api/tickets/verify", async (
    TicketSignatureRequest request,
    ITicketSignatureService service,
    IAuthorizationService authorization,
    CancellationToken ct) =>
{
    authorization.RequireRole(UserRole.Administrator, UserRole.Cashier, UserRole.Controller);
    return Results.Ok(await service.VerifySignatureAsync(request.Payload, request.Signature, ct));
});

await using (var scope = app.Services.CreateAsyncScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await initializer.InitializeAsync(applyMigrations: false);
}

await app.RunAsync();

public sealed record TicketCodeRequest(string Code);
public sealed record TicketPayloadRequest(string Payload);
public sealed record TicketSignatureRequest(string Payload, string Signature);
public sealed record UpdateAccountEmailRequest(string Email);
public sealed record SendInvoiceRequest(Guid DepartureId, string RecipientEmail);
