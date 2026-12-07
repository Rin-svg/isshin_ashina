using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class AccountManagementServiceTests
{
    [Fact]
    public async Task CreateAsync_RequiresAdministratorSession()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var sessions = new UserSessionService(TimeProvider.System);
        var service = new AccountManagementService(context, new Pbkdf2PasswordHasher(), sessions);

        Assert.False(await service.CreateAsync(
            "cashier",
            "a sufficiently long password",
            "cashier@example.com",
            UserRole.Cashier));
        Assert.Empty(await context.Users.ToListAsync());
    }

    [Fact]
    public async Task CreateAsync_CreatesRequestedRoleWithHashedPassword()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var sessions = CreateAdministratorSession();
        var hasher = new Pbkdf2PasswordHasher();
        var service = new AccountManagementService(context, hasher, sessions);

        Assert.True(await service.CreateAsync(
            " cashier ",
            "a sufficiently long password",
            "cashier@example.com",
            UserRole.Cashier));
        Assert.False(await service.CreateAsync(
            "cashier",
            "another sufficiently long password",
            "cashier@example.com",
            UserRole.Cashier));

        var account = await context.Users.SingleAsync();
        Assert.Equal("cashier", account.Username);
        Assert.Equal("cashier@example.com", account.Email);
        Assert.Equal(UserRole.Cashier, account.Role);
        Assert.True(hasher.Verify("a sufficiently long password", account.PasswordHash));
    }

    [Fact]
    public async Task CreateAsync_RejectsWeakPassword()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var service = new AccountManagementService(
            context,
            new Pbkdf2PasswordHasher(),
            CreateAdministratorSession());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => service.CreateAsync("cashier", "short", "cashier@example.com", UserRole.Cashier));
    }

    [Fact]
    public async Task CreateAsync_RejectsInvalidEmail()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var service = new AccountManagementService(
            context,
            new Pbkdf2PasswordHasher(),
            CreateAdministratorSession());

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.CreateAsync(
                "cashier",
                "a sufficiently long password",
                "not-an-email",
                UserRole.Cashier));
    }

    [Fact]
    public async Task UpdateCurrentEmailAsync_SavesEmailForAuthenticatedAdministrator()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var account = new UserAccount("admin", "hash", UserRole.Administrator);
        context.Users.Add(account);
        await context.SaveChangesAsync();

        var sessions = new UserSessionService(TimeProvider.System);
        sessions.Start(new AuthenticationResult(true, account.Id, account.Username, account.Role));
        var service = new AccountManagementService(context, new Pbkdf2PasswordHasher(), sessions);

        Assert.True(await service.UpdateCurrentEmailAsync(" admin@example.com "));
        Assert.Equal("admin@example.com", (await context.Users.SingleAsync()).Email);
    }

    [Fact]
    public async Task UpdateCurrentEmailAsync_RequiresAdministratorSession()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var service = new AccountManagementService(
            context,
            new Pbkdf2PasswordHasher(),
            new UserSessionService(TimeProvider.System));

        Assert.False(await service.UpdateCurrentEmailAsync("admin@example.com"));
    }

    private static UserSessionService CreateAdministratorSession()
    {
        var sessions = new UserSessionService(TimeProvider.System);
        sessions.Start(new AuthenticationResult(true, Guid.NewGuid(), "admin", UserRole.Administrator));
        return sessions;
    }

    private static async Task<SqliteConnection> CreateDatabaseAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        return connection;
    }

    private static IsshinDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);
}
