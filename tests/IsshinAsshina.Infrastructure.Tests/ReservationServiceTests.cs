using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using IsshinAsshina.Infrastructure.Tickets;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class ReservationServiceTests
{
    [Fact]
    public async Task ReservationOperations_RequireAuthorizedRole()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Controller);
        var departure = await fixture.AddDepartureAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => fixture.Service.ReserveAsync(departure.Id, "A01", "Voyageur"));
    }

    [Fact]
    public async Task GetDeparturesAsync_ReturnsSeatCapacityAndOrdersDepartures()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Controller);
        var firstBus = new Bus("AA-100-AA", 40);
        var secondBus = new Bus("AA-200-AA", 32);
        var route = new Route("Abidjan", "Bouaké", 120);
        var earlierDeparture = new Departure(
            route.Id,
            firstBus.Id,
            fixture.Clock.GetUtcNow().AddHours(1),
            fixture.Clock.GetUtcNow().AddHours(3));
        var laterDeparture = new Departure(
            route.Id,
            secondBus.Id,
            fixture.Clock.GetUtcNow().AddHours(4),
            fixture.Clock.GetUtcNow().AddHours(6));
        fixture.Context.AddRange(firstBus, secondBus, route, laterDeparture, earlierDeparture);
        await fixture.Context.SaveChangesAsync();

        var departures = await fixture.Service.GetDeparturesAsync();

        Assert.Equal(
            new[] { earlierDeparture.Id, laterDeparture.Id },
            departures.Select(departure => departure.Id));
        Assert.Equal(new[] { 40, 32 }, departures.Select(departure => departure.SeatCapacity));
    }

    [Fact]
    public async Task ReserveAsync_ReturnsAvailableSeatsAndRejectsDuplicateSeat()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();

        var availableBefore = await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id);
        Assert.Contains("A01", availableBefore);

        var reservationId = await fixture.Service.ReserveAsync(departure.Id, " a01 ", " Voyageur ");

        var availableAfter = await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id);
        Assert.DoesNotContain("A01", availableAfter);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.ReserveAsync(departure.Id, "A01", "Autre voyageur"));

        var reservation = await fixture.Context.Reservations.SingleAsync(candidate => candidate.Id == reservationId);
        Assert.Equal("A01", reservation.SeatNumber);
        Assert.Equal("Voyageur", reservation.PassengerName);
    }

    [Fact]
    public async Task ReserveAsync_StoresTheSelectedTravelClassAndFareSnapshot()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var travelClass = new TravelClass("Confort", 8500m, TicketCategory.Vip, 25);
        fixture.Context.TravelClasses.Add(travelClass);
        await fixture.Context.SaveChangesAsync();

        var reservationId = await fixture.Service.ReserveAsync(
            departure.Id,
            "A03",
            "Voyageur",
            travelClass.Id);
        var reservation = await fixture.Context.Reservations
            .SingleAsync(candidate => candidate.Id == reservationId);

        Assert.Equal("Confort", reservation.TravelClassName);
        Assert.Equal(8500m, reservation.FareAmount);
        Assert.Equal(TicketCategory.Vip, reservation.TicketCategory);
        Assert.Equal(25, reservation.IncludedBaggageKg);
        Assert.Equal(new TravelClassListItem(travelClass.Id, "Confort", 8500m, TicketCategory.Vip, 25),
            Assert.Single(await fixture.Service.GetTravelClassesForSaleAsync()));
    }

    [Fact]
    public async Task ReserveAsync_AppliesAnActivePromotionAndStoresTheDiscountedFare()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var travelClass = new TravelClass(
            "Promotion",
            10000m,
            promotionDiscountPercent: 20,
            promotionStartsAtUtc: fixture.Clock.GetUtcNow().AddHours(-1),
            promotionEndsAtUtc: fixture.Clock.GetUtcNow().AddHours(1));
        fixture.Context.TravelClasses.Add(travelClass);
        await fixture.Context.SaveChangesAsync();

        var reservationId = await fixture.Service.ReserveAsync(
            departure.Id,
            "A14",
            "Voyageur",
            travelClass.Id);

        var reservation = await fixture.Context.Reservations
            .SingleAsync(item => item.Id == reservationId);
        Assert.Equal(8000m, reservation.FareAmount);
        var listedClass = Assert.Single(await fixture.Service.GetTravelClassesForSaleAsync());
        Assert.Equal(20, listedClass.PromotionDiscountPercent);
    }

    [Fact]
    public async Task ReserveAsync_AppliesLoyaltyDiscountAfterOneHundredPoints()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var travelClass = new TravelClass("Fidélité", 10000m);
        fixture.Context.TravelClasses.Add(travelClass);
        await fixture.Context.SaveChangesAsync();

        for (var index = 1; index <= 10; index++)
        {
            var reservationId = await fixture.Service.ReserveAsync(
                departure.Id,
                $"A{index:D2}",
                "Voyageur fidèle",
                travelClass.Id);
            await fixture.Service.MarkPaidAsync(reservationId);
        }

        var profile = await new LoyaltyService(
            fixture.Context,
            new AuthorizationService(fixture.Session)).GetProfileAsync("voyageur fidèle");
        var discountedReservationId = await fixture.Service.ReserveAsync(
            departure.Id,
            "A11",
            "Voyageur fidèle",
            travelClass.Id);
        var discountedReservation = await fixture.Context.Reservations
            .SingleAsync(candidate => candidate.Id == discountedReservationId);

        Assert.Equal(new PassengerLoyaltyProfile(100, "Argent", 5, 10), profile);
        Assert.Equal(9500m, discountedReservation.FareAmount);
    }

    [Fact]
    public async Task ReservationLifecycle_AllowsPaidBoardingAndCancelledSeats()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var reservationId = await fixture.Service.ReserveAsync(departure.Id, "A02", "Voyageur");

        await fixture.Service.MarkPaidAsync(reservationId);
        var reservation = await fixture.Context.Reservations.SingleAsync(candidate => candidate.Id == reservationId);
        Assert.Equal(fixture.Clock.GetUtcNow(), reservation.PaidAtUtc);

        await fixture.Service.CancelAsync(reservationId);

        reservation = await fixture.Context.Reservations.SingleAsync(candidate => candidate.Id == reservationId);
        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);

        var available = await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id);
        Assert.Contains("A02", available);

        var replacementId = await fixture.Service.ReserveAsync(departure.Id, "A02", "Nouveau voyageur");
        await fixture.Service.MarkPaidAsync(replacementId);

        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "controller",
            UserRole.Controller));
        reservation = await fixture.Context.Reservations.SingleAsync(candidate => candidate.Id == replacementId);
        var ticket = new TicketQrData(
            reservation.Id,
            $"ISS-{reservation.Id.ToString("N")[..12].ToUpperInvariant()}",
            reservation.SeatNumber,
            departure.DepartureAt.UtcDateTime.Ticks);
        var signedCode = $"{ticket.ToPayload()}|{fixture.Signer.CreateSignature(ticket.ToPayload())}";
        Assert.Equal("Billet valide. Embarquement confirmé.",
            await fixture.Service.ValidateAndBoardTicketAsync(signedCode));
        Assert.Equal("Billet déjà utilisé : ce passager a déjà été embarqué.",
            await fixture.Service.ValidateAndBoardTicketAsync(signedCode));

        reservation = await fixture.Context.Reservations.SingleAsync(candidate => candidate.Id == replacementId);
        Assert.Equal(ReservationStatus.Boarded, reservation.Status);
        Assert.True(await new AuditTrailService(
            fixture.Context,
            fixture.Session,
            fixture.Clock,
            new TestAuditIntegrityKey()).VerifyIntegrityAsync());
    }

    [Fact]
    public async Task RefundAsync_RefundsFullPaidFareAndReleasesSeatBeforeDeparture()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var travelClass = new TravelClass("Remboursable", 8500m);
        fixture.Context.TravelClasses.Add(travelClass);
        await fixture.Context.SaveChangesAsync();
        var reservationId = await fixture.Service.ReserveAsync(
            departure.Id,
            "A05",
            "Voyageur",
            travelClass.Id);
        await fixture.Service.MarkPaidAsync(reservationId);

        await fixture.Service.RefundAsync(reservationId);

        var reservation = await fixture.Context.Reservations
            .SingleAsync(item => item.Id == reservationId);
        var refund = await fixture.Context.ReservationRefunds
            .SingleAsync(item => item.ReservationId == reservationId);
        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);
        Assert.Equal(8500m, refund.Amount);
        Assert.Equal(fixture.Clock.GetUtcNow(), refund.ProcessedAtUtc);
        Assert.Contains("A05", await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id));
        var item = Assert.Single(await fixture.Service.GetReservationsAsync(departure.Id));
        Assert.Equal(8500m, item.RefundAmount);
        Assert.NotNull(item.RefundedAtUtc);
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Service.RefundAsync(reservationId));
        Assert.True(await new AuditTrailService(
            fixture.Context,
            fixture.Session,
            fixture.Clock,
            new TestAuditIntegrityKey()).VerifyIntegrityAsync());
    }

    [Fact]
    public async Task PaymentsAndRefunds_TrackPartialAmountsAndReleaseSeatOnlyAfterFullRefund()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var travelClass = new TravelClass("Paiement fractionné", 10000m);
        fixture.Context.TravelClasses.Add(travelClass);
        await fixture.Context.SaveChangesAsync();
        var reservationId = await fixture.Service.ReserveAsync(
            departure.Id,
            "A12",
            "Voyageur",
            travelClass.Id);

        await fixture.Service.RecordPaymentAsync(reservationId, 4000m, PaymentMethod.MobileMoney);
        var reservation = await fixture.Context.Reservations
            .SingleAsync(item => item.Id == reservationId);
        Assert.Equal(ReservationStatus.Reserved, reservation.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.RefundAsync(reservationId, 1000m));

        await fixture.Service.RecordPaymentAsync(reservationId, 6000m, PaymentMethod.Cash);
        reservation = await fixture.Context.Reservations
            .SingleAsync(item => item.Id == reservationId);
        Assert.Equal(ReservationStatus.Paid, reservation.Status);
        fixture.Context.Entry(reservation).State = EntityState.Detached;
        await fixture.Context.Reservations
            .Where(item => item.Id == reservationId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(
                item => item.Status,
                ReservationStatus.Reserved));
        await fixture.Service.MarkPaidAsync(reservationId);
        reservation = await fixture.Context.Reservations
            .AsNoTracking()
            .SingleAsync(item => item.Id == reservationId);
        Assert.Equal(ReservationStatus.Paid, reservation.Status);

        await fixture.Service.RefundAsync(reservationId, 2500m);
        Assert.DoesNotContain("A12", await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id));
        var item = Assert.Single(await fixture.Service.GetReservationsAsync(departure.Id));
        Assert.Equal(10000m, item.AmountPaid);
        Assert.Equal(2500m, item.RefundAmount);
        Assert.Equal(PaymentMethod.Cash, item.LastPaymentMethod);

        await fixture.Service.RefundAsync(reservationId);
        reservation = await fixture.Context.Reservations
            .SingleAsync(candidate => candidate.Id == reservationId);
        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);
        Assert.Contains("A12", await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id));
        var refund = await fixture.Context.ReservationRefunds
            .SingleAsync(candidate => candidate.ReservationId == reservationId);
        Assert.Equal(10000m, refund.Amount);
        var refundTransactions = await fixture.Context.ReservationRefundTransactions
            .Where(candidate => candidate.ReservationId == reservationId)
            .Select(candidate => candidate.Amount)
            .ToArrayAsync();
        Assert.Equal(2, refundTransactions.Length);
        Assert.Equal(10000m, refundTransactions.Sum());

        var partialReservationId = await fixture.Service.ReserveAsync(
            departure.Id,
            "A13",
            "Passager annulant",
            travelClass.Id);
        await fixture.Service.RecordPaymentAsync(partialReservationId, 2000m, PaymentMethod.MobileMoney);
        await fixture.Service.CancelAsync(partialReservationId);
        var partialRefund = await fixture.Context.ReservationRefunds
            .SingleAsync(candidate => candidate.ReservationId == partialReservationId);
        Assert.Equal(2000m, partialRefund.Amount);
        Assert.Contains("A13", await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id));

        var balanceReservationId = await fixture.Service.ReserveAsync(
            departure.Id,
            "A16",
            "Passager solde",
            travelClass.Id);
        await fixture.Service.RecordPaymentAsync(balanceReservationId, 3000m, PaymentMethod.MobileMoney);
        await fixture.Service.MarkPaidAsync(balanceReservationId);
        var balanceReservation = await fixture.Context.Reservations
            .SingleAsync(candidate => candidate.Id == balanceReservationId);
        Assert.Equal(ReservationStatus.Paid, balanceReservation.Status);
        Assert.Equal(10000m, balanceReservation.TotalPaidAmount);
    }

    [Fact]
    public async Task RecordPaymentAsync_ConcurrentPaymentsCannotExceedReservationFare()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var travelClass = new TravelClass("Concurrent", 10000m);
        fixture.Context.TravelClasses.Add(travelClass);
        await fixture.Context.SaveChangesAsync();
        var reservationId = await fixture.Service.ReserveAsync(
            departure.Id,
            "A15",
            "Voyageur",
            travelClass.Id);
        await using var secondContext = fixture.CreateContext();
        var authorization = new AuthorizationService(fixture.Session);
        var secondService = new ReservationService(
            secondContext,
            authorization,
            new AuditTrailService(secondContext, fixture.Session, fixture.Clock, new TestAuditIntegrityKey()),
            new LoyaltyService(secondContext, authorization),
            fixture.Signer,
            fixture.Clock);

        var results = await Task.WhenAll(
            CapturePaymentAsync(fixture.Service, reservationId, 6000m),
            CapturePaymentAsync(secondService, reservationId, 6000m));

        Assert.Single(results, success => success);
        var totalPaid = await fixture.Context.ReservationPayments
            .Where(payment => payment.ReservationId == reservationId)
            .SumAsync(payment => payment.Amount);
        Assert.Equal(6000m, totalPaid);
        var reservation = await fixture.Context.Reservations
            .AsNoTracking()
            .SingleAsync(item => item.Id == reservationId);
        Assert.Equal(6000m, reservation.TotalPaidAmount);
        Assert.Equal(ReservationStatus.Reserved, reservation.Status);
    }

    private static async Task<bool> CapturePaymentAsync(
        ReservationService service,
        Guid reservationId,
        decimal amount)
    {
        try
        {
            await service.RecordPaymentAsync(reservationId, amount, PaymentMethod.Cash);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode is 5 or 6)
        {
            return false;
        }
    }

    [Fact]
    public async Task RefundAsync_RejectsUnpaidReservationsAndControllers()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var reservationId = await fixture.Service.ReserveAsync(departure.Id, "A06", "Voyageur");

        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Service.RefundAsync(reservationId));

        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(true, Guid.NewGuid(), "controller", UserRole.Controller));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.Service.RefundAsync(reservationId));
    }

    [Fact]
    public async Task SearchPassengerHistoryAsync_FiltersDecryptedNamesAndRestrictsRole()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var reservationId = await fixture.Service.ReserveAsync(departure.Id, "A07", "Élodie Traoré");

        var history = await fixture.Service.SearchPassengerHistoryAsync("lodie tra");

        var result = Assert.Single(history);
        Assert.Equal(reservationId, result.ReservationId);
        Assert.Equal("Élodie Traoré", result.PassengerName);
        Assert.Equal("Abidjan → Bouaké", result.RouteDisplayName);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => fixture.Service.SearchPassengerHistoryAsync("a"));

        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(true, Guid.NewGuid(), "controller", UserRole.Controller));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => fixture.Service.SearchPassengerHistoryAsync("Élodie"));
    }

    [Fact]
    public async Task GetUpcomingDepartureNotificationsAsync_ShowsCountsWithoutPassengerData()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var paidId = await fixture.Service.ReserveAsync(departure.Id, "A08", "Passager secret");
        await fixture.Service.MarkPaidAsync(paidId);
        await fixture.Service.ReserveAsync(departure.Id, "A09", "Autre passager");

        var notification = Assert.Single(await fixture.Service.GetUpcomingDepartureNotificationsAsync());

        Assert.Equal(departure.Id, notification.DepartureId);
        Assert.Equal(1, notification.PaidPassengers);
        Assert.Equal(1, notification.UnpaidReservations);
        Assert.DoesNotContain("Passager secret", notification.DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Waitlist_PromotesTheOldestPassengerIntoAReleasedSeat()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var travelClass = new TravelClass("Attente", 7000m);
        fixture.Context.TravelClasses.Add(travelClass);
        await fixture.Context.SaveChangesAsync();

        for (var index = 1; index <= 40; index++)
        {
            await fixture.Service.ReserveAsync(departure.Id, $"A{index:D2}", $"Passager {index}");
        }

        var firstEntryId = await fixture.Service.JoinWaitlistAsync(
            departure.Id,
            "Passager en attente",
            travelClass.Id);
        var waitlistItem = Assert.Single(await fixture.Service.GetWaitlistAsync(departure.Id));
        Assert.Equal(firstEntryId, waitlistItem.Id);
        Assert.Null(waitlistItem.PromotedReservationId);

        var firstReservation = await fixture.Context.Reservations
            .SingleAsync(reservation => reservation.DepartureId == departure.Id
                && reservation.SeatNumber == "A01");
        await fixture.Service.CancelAsync(firstReservation.Id);

        waitlistItem = Assert.Single(await fixture.Service.GetWaitlistAsync(departure.Id));
        Assert.NotNull(waitlistItem.PromotedReservationId);
        Assert.Equal(fixture.Clock.GetUtcNow(), waitlistItem.PromotedAtUtc);
        var promoted = await fixture.Context.Reservations
            .SingleAsync(reservation => reservation.Id == waitlistItem.PromotedReservationId);
        Assert.Equal("A01", promoted.SeatNumber);
        Assert.Equal("Passager en attente", promoted.PassengerName);
        Assert.Equal(7000m, promoted.FareAmount);
        Assert.DoesNotContain("A01", await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id));
    }

    [Fact]
    public async Task GetReservationsAsync_HidesFareFromControllerButPreservesItForCashier()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var travelClass = new TravelClass("Confort", 8500m);
        fixture.Context.TravelClasses.Add(travelClass);
        await fixture.Context.SaveChangesAsync();
        var reservationId = await fixture.Service.ReserveAsync(
            departure.Id,
            "A01",
            "Voyageur",
            travelClass.Id);

        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "controller",
            UserRole.Controller));
        var controllerItem = Assert.Single(await fixture.Service.GetReservationsAsync(departure.Id));

        Assert.False(controllerItem.CanViewFare);
        Assert.Equal(0m, controllerItem.FareAmount);
        Assert.DoesNotContain("FCFA", controllerItem.DisplayName, StringComparison.Ordinal);

        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "cashier",
            UserRole.Cashier));
        var cashierItem = Assert.Single(await fixture.Service.GetReservationsAsync(departure.Id));

        Assert.Equal(reservationId, cashierItem.Id);
        Assert.True(cashierItem.CanViewFare);
        Assert.Equal(8500m, cashierItem.FareAmount);
        Assert.Contains("FCFA", cashierItem.DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ValidateAndBoardTicketAsync_ConcurrentValidationOnlyBoardsOnce()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var reservationId = await fixture.Service.ReserveAsync(departure.Id, "A06", "Voyageur");
        await fixture.Service.MarkPaidAsync(reservationId);
        var reservation = await fixture.Context.Reservations
            .SingleAsync(candidate => candidate.Id == reservationId);
        var ticket = new TicketQrData(
            reservation.Id,
            $"ISS-{reservation.Id.ToString("N")[..12].ToUpperInvariant()}",
            reservation.SeatNumber,
            departure.DepartureAt.UtcDateTime.Ticks);
        var payload = ticket.ToPayload();
        var signedCode = $"{payload}|{fixture.Signer.CreateSignature(payload)}";

        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "controller",
            UserRole.Controller));
        await using var concurrentContext = fixture.CreateContext();
        var concurrentAuthorization = new AuthorizationService(fixture.Session);
        var concurrentService = new ReservationService(
            concurrentContext,
            concurrentAuthorization,
            new AuditTrailService(
                concurrentContext,
                fixture.Session,
                fixture.Clock,
                new TestAuditIntegrityKey()),
            new LoyaltyService(concurrentContext, concurrentAuthorization),
            fixture.Signer,
            fixture.Clock);

        var results = await Task.WhenAll(
            fixture.Service.ValidateAndBoardTicketAsync(signedCode),
            concurrentService.ValidateAndBoardTicketAsync(signedCode));

        Assert.Single(results, result => result == "Billet valide. Embarquement confirmé.");
        Assert.Single(results, result => result != "Billet valide. Embarquement confirmé.");
        var storedReservation = await fixture.Context.Reservations
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == reservationId);
        Assert.Equal(ReservationStatus.Boarded, storedReservation.Status);
        Assert.Equal(
            1,
            await fixture.Context.AuditLogEntries.CountAsync(
                entry => entry.Action == "ticket.boarding.succeeded"));
        Assert.True(await new AuditTrailService(
            fixture.Context,
            fixture.Session,
            fixture.Clock,
            new TestAuditIntegrityKey()).VerifyIntegrityAsync());
    }

    [Fact]
    public async Task ValidateAndBoardTicketAsync_RejectsTamperedUnpaidAndWrongRoleTickets()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var reservationId = await fixture.Service.ReserveAsync(departure.Id, "A03", "Voyageur");
        var unpaidReservationId = await fixture.Service.ReserveAsync(departure.Id, "A04", "Autre voyageur");
        var ticket = new TicketQrData(
            reservationId,
            $"ISS-{reservationId.ToString("N")[..12].ToUpperInvariant()}",
            "A03",
            departure.DepartureAt.UtcDateTime.Ticks);
        var unsignedPayload = ticket.ToPayload();
        var signedCode = $"{unsignedPayload}|{fixture.Signer.CreateSignature(unsignedPayload)}";
        var unpaidTicket = new TicketQrData(
            unpaidReservationId,
            $"ISS-{unpaidReservationId.ToString("N")[..12].ToUpperInvariant()}",
            "A04",
            departure.DepartureAt.UtcDateTime.Ticks);
        var unpaidPayload = unpaidTicket.ToPayload();
        var signedUnpaidCode = $"{unpaidPayload}|{fixture.Signer.CreateSignature(unpaidPayload)}";
        await fixture.Service.MarkPaidAsync(reservationId);
        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "controller",
            UserRole.Controller));
        Assert.StartsWith("Billet refusé",
            await fixture.Service.ValidateAndBoardTicketAsync(signedUnpaidCode));

        var tamperedCode = signedCode.Replace("|A03|", "|A04|", StringComparison.Ordinal);
        Assert.StartsWith("Billet invalide",
            await fixture.Service.ValidateAndBoardTicketAsync(tamperedCode));

        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "cashier",
            UserRole.Cashier));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => fixture.Service.ValidateAndBoardTicketAsync(signedCode));
    }

    [Fact]
    public async Task ReserveAsync_ConcurrentRequestsForSameSeatOnlyAllowOneReservation()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        await using var concurrentContext = fixture.CreateContext();
        var concurrentAuthorization = new AuthorizationService(fixture.Session);
        var concurrentAuditTrail = new AuditTrailService(
            concurrentContext,
            fixture.Session,
            fixture.Clock,
            new TestAuditIntegrityKey());
        var concurrentService = new ReservationService(
            concurrentContext,
            concurrentAuthorization,
            concurrentAuditTrail,
            new LoyaltyService(concurrentContext, concurrentAuthorization),
            fixture.Signer,
            fixture.Clock);

        var attempts = await Task.WhenAll(
            CaptureReservationAsync(fixture.Service, departure.Id, "A05", "Voyageur 1"),
            CaptureReservationAsync(concurrentService, departure.Id, "A05", "Voyageur 2"));

        Assert.Single(attempts, attempt => attempt.ReservationId.HasValue);
        Assert.Single(attempts, attempt => attempt.Error is not null);
        Assert.Equal(1, await fixture.Context.Reservations
            .CountAsync(reservation => reservation.DepartureId == departure.Id
                && reservation.SeatNumber == "A05"
                && reservation.Status != ReservationStatus.Cancelled));
    }

    private static async Task<(Guid? ReservationId, Exception? Error)> CaptureReservationAsync(
        ReservationService service,
        Guid departureId,
        string seatNumber,
        string passengerName)
    {
        try
        {
            return (await service.ReserveAsync(departureId, seatNumber, passengerName), null);
        }
        catch (InvalidOperationException exception)
        {
            return (null, exception);
        }
    }

    [Fact]
    public async Task ReserveAsync_RejectsPastDepartureUnavailableBusAndInvalidSeat()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var bus = new Bus("AA-100-AA", 40);
        bus.SetStatus(BusStatus.InMaintenance);
        var route = new Route("Abidjan", "Bouaké", 120);
        var departure = new Departure(
            route.Id,
            bus.Id,
            fixture.Clock.GetUtcNow().AddHours(1),
            fixture.Clock.GetUtcNow().AddHours(3));
        fixture.Context.AddRange(bus, route, departure);
        await fixture.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.ReserveAsync(departure.Id, "A01", "Voyageur"));

        bus.SetStatus(BusStatus.Available);
        await fixture.Context.SaveChangesAsync();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => fixture.Service.ReserveAsync(departure.Id, "A99", "Voyageur"));

        fixture.Clock.Advance(TimeSpan.FromHours(2));
        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "cashier",
            UserRole.Cashier));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.ReserveAsync(departure.Id, "A01", "Voyageur"));
    }

    private static async Task<ReservationFixture> CreateFixtureAsync(UserRole role)
    {
        var connectionString = $"Data Source={Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();
        var context = new IsshinDbContext(
            new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connectionString).Options,
            TestPassengerDataProtector.Instance);
        await context.Database.MigrateAsync();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero));
        var session = new UserSessionService(clock);
        session.Start(new AuthenticationResult(true, Guid.NewGuid(), "cashier", role));
        var authorization = new AuthorizationService(session);
        var auditTrail = new AuditTrailService(context, session, clock, new TestAuditIntegrityKey());
        var signer = new HmacTicketSignatureService(Enumerable.Range(0, 32).Select(value => (byte)value).ToArray());
        var service = new ReservationService(
            context,
            authorization,
            auditTrail,
            new LoyaltyService(context, authorization),
            signer,
            clock);
        return new ReservationFixture(connectionString, connection, context, clock, session, signer, service);
    }

    private sealed class ReservationFixture(
        string connectionString,
        SqliteConnection connection,
        IsshinDbContext context,
        FixedTimeProvider clock,
        UserSessionService session,
        HmacTicketSignatureService signer,
        ReservationService service) : IAsyncDisposable
    {
        public string ConnectionString { get; } = connectionString;
        public IsshinDbContext Context { get; } = context;
        public FixedTimeProvider Clock { get; } = clock;
        public UserSessionService Session { get; } = session;
        public HmacTicketSignatureService Signer { get; } = signer;
        public ReservationService Service { get; } = service;

        public async Task<Departure> AddDepartureAsync()
        {
            var bus = new Bus("AA-100-AA", 40);
            var route = new Route("Abidjan", "Bouaké", 120);
            var departure = new Departure(
                route.Id,
                bus.Id,
                Clock.GetUtcNow().AddHours(1),
                Clock.GetUtcNow().AddHours(3));
            Context.AddRange(bus, route, departure);
            await Context.SaveChangesAsync();
            return departure;
        }

        public IsshinDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(ConnectionString).Options,
                TestPassengerDataProtector.Instance);

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await connection.DisposeAsync();
            Signer.Dispose();
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now = _now.Add(duration);
    }
}
