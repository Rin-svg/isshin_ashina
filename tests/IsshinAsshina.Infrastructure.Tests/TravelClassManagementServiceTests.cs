using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class TravelClassManagementServiceTests
{
    [Fact]
    public async Task TravelClasses_CanBeCreatedListedUpdatedAndDeleted()
    {
        await using var fixture = await CreateFixtureAsync();

        var classId = await fixture.Service.AddTravelClassAsync("  Confort ", 8250.50m);

        var created = Assert.Single(await fixture.Service.GetTravelClassesAsync());
        Assert.Equal(classId, created.Id);
        Assert.Equal("Confort", created.Name);
        Assert.Equal(8250.50m, created.BaseFare);

        await fixture.Service.UpdateTravelClassAsync(classId, "Premium", 9500m);

        var updated = Assert.Single(await fixture.Service.GetTravelClassesAsync());
        Assert.Equal("Premium", updated.Name);
        Assert.Equal(9500m, updated.BaseFare);

        await fixture.Service.DeleteTravelClassAsync(classId);

        Assert.Empty(await fixture.Service.GetTravelClassesAsync());
    }

    [Fact]
    public async Task TravelClass_CanStoreChildCategoryAndBaggageAllowance()
    {
        await using var fixture = await CreateFixtureAsync();

        var classId = await fixture.Service.AddTravelClassAsync(
            "Enfant avec bagage",
            3000m,
            category: TicketCategory.Child,
            includedBaggageKg: 10);
        var travelClass = Assert.Single(await fixture.Service.GetTravelClassesAsync());

        Assert.Equal(classId, travelClass.Id);
        Assert.Equal(TicketCategory.Child, travelClass.Category);
        Assert.Equal(10, travelClass.IncludedBaggageKg);
        Assert.Contains("10 kg", travelClass.DisplayName);

        await fixture.Service.UpdateTravelClassAsync(
            classId,
            "Enfant sans bagage",
            2500m,
            category: TicketCategory.Child,
            includedBaggageKg: 0);

        var updated = Assert.Single(await fixture.Service.GetTravelClassesAsync());
        Assert.Equal(TicketCategory.Child, updated.Category);
        Assert.Equal(0, updated.IncludedBaggageKg);
    }

    [Fact]
    public async Task AddTravelClassAsync_RejectsCaseInsensitiveDuplicateName()
    {
        await using var fixture = await CreateFixtureAsync();
        await fixture.Service.AddTravelClassAsync("Confort", 8000m);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.AddTravelClassAsync(" confort ", 9000m));

        Assert.Contains("déjà", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(await fixture.Context.TravelClasses.ToListAsync());
    }

    [Fact]
    public async Task UpdateTravelClassAsync_RejectsDuplicateNameWithoutChangingExistingClass()
    {
        await using var fixture = await CreateFixtureAsync();
        var firstId = await fixture.Service.AddTravelClassAsync("Simple", 5000m);
        await fixture.Service.AddTravelClassAsync("VIP", 12000m);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.UpdateTravelClassAsync(firstId, "vip", 7000m));

        var unchanged = await fixture.Context.TravelClasses.SingleAsync(item => item.Id == firstId);
        Assert.Equal("Simple", unchanged.Name);
        Assert.Equal(5000m, unchanged.BaseFare);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(41)]
    public async Task AddTravelClassAsync_ValidatesNameAndFare(int invalidValue)
    {
        await using var fixture = await CreateFixtureAsync();

        if (invalidValue == -1)
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => fixture.Service.AddTravelClassAsync("VIP", -1m));
        }
        else
        {
            var name = invalidValue == 0 ? " " : new string('x', invalidValue);
            await Assert.ThrowsAnyAsync<ArgumentException>(
                () => fixture.Service.AddTravelClassAsync(name, 1000m));
        }
    }

    [Fact]
    public async Task TravelClassManagement_RequiresAdministratorSession()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => fixture.Service.GetTravelClassesAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => fixture.Service.AddTravelClassAsync("VIP", 12000m));
    }

    private static async Task<ServiceFixture> CreateFixtureAsync(
        UserRole role = UserRole.Administrator)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var context = new IsshinDbContext(
            new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);
        await context.Database.MigrateAsync();
        var session = new UserSessionService(TimeProvider.System);
        session.Start(new AuthenticationResult(true, Guid.NewGuid(), "test", role));
        var service = new TravelClassManagementService(
            context,
            new AuthorizationService(session),
            new AuditTrailService(context, session, TimeProvider.System, new TestAuditIntegrityKey()));
        return new ServiceFixture(connection, context, service);
    }

    private sealed class ServiceFixture(
        SqliteConnection connection,
        IsshinDbContext context,
        TravelClassManagementService service) : IAsyncDisposable
    {
        public IsshinDbContext Context { get; } = context;
        public TravelClassManagementService Service { get; } = service;

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
