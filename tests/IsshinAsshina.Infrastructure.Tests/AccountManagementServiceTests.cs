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

    [Fact]
    public async Task GetAccountsAsync_RequiresAdministratorAndDoesNotExposePasswordHashes()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var account = new UserAccount("cashier", "secret-hash", UserRole.Cashier, "cashier@example.com");
        context.Users.Add(account);
        await context.SaveChangesAsync();
        var service = new AccountManagementService(
            context,
            new Pbkdf2PasswordHasher(),
            CreateAdministratorSession());

        var accounts = await service.GetAccountsAsync();

        var listedAccount = Assert.Single(accounts);
        Assert.Equal(account.Id, listedAccount.Id);
        Assert.Equal("cashier", listedAccount.Username);
        Assert.Equal("cashier@example.com", listedAccount.Email);
        Assert.Equal(UserRole.Cashier, listedAccount.Role);
        Assert.DoesNotContain("PasswordHash", listedAccount.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UpdateAsync_UpdatesProfileAndOnlyChangesPasswordWhenProvided()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var admin = new UserAccount("admin", "admin-hash", UserRole.Administrator, "admin@example.com");
        var target = new UserAccount("cashier", "old-hash", UserRole.Cashier, "cashier@example.com");
        context.Users.AddRange(admin, target);
        await context.SaveChangesAsync();
        var hasher = new Pbkdf2PasswordHasher();
        var service = new AccountManagementService(
            context,
            hasher,
            CreateAdministratorSession(admin));

        Assert.True(await service.UpdateAsync(
            target.Id,
            " cashier-new ",
            " cashier.new@example.com ",
            UserRole.Controller,
            "a newly chosen secure password"));

        var updated = await context.Users.SingleAsync(user => user.Id == target.Id);
        Assert.Equal("cashier-new", updated.Username);
        Assert.Equal("cashier.new@example.com", updated.Email);
        Assert.Equal(UserRole.Controller, updated.Role);
        Assert.True(hasher.Verify("a newly chosen secure password", updated.PasswordHash));
        Assert.False(hasher.Verify("old password", updated.PasswordHash));
        Assert.False(await service.UpdateAsync(
            target.Id,
            "admin",
            "cashier.new@example.com",
            UserRole.Controller,
            null));
        Assert.True(await service.UpdateAsync(
            target.Id,
            "cashier-new",
            " ",
            UserRole.Controller,
            null));
        Assert.Null((await context.Users.SingleAsync(user => user.Id == target.Id)).Email);
        Assert.True(hasher.Verify("a newly chosen secure password", updated.PasswordHash));
    }

    [Fact]
    public async Task UpdateAsync_CannotDemoteLastAdministratorOrTakeRoleFromCurrentAdministrator()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var admin = new UserAccount("admin", "admin-hash", UserRole.Administrator, "admin@example.com");
        context.Users.Add(admin);
        await context.SaveChangesAsync();
        var service = new AccountManagementService(
            context,
            new Pbkdf2PasswordHasher(),
            CreateAdministratorSession(admin));

        Assert.False(await service.UpdateAsync(
            admin.Id,
            admin.Username,
            "admin@example.com",
            UserRole.Cashier,
            null));
        Assert.False(await service.SetActiveAsync(admin.Id, false));
        Assert.Equal(UserRole.Administrator, (await context.Users.SingleAsync()).Role);
    }

    [Fact]
    public async Task SetActiveAsync_DeactivatesAccountAndRevokesItsSession()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var admin = new UserAccount("admin", "admin-hash", UserRole.Administrator, "admin@example.com");
        var target = new UserAccount("cashier", "cashier-hash", UserRole.Cashier, "cashier@example.com");
        context.Users.AddRange(admin, target);
        await context.SaveChangesAsync();
        var sessions = CreateAdministratorSession(admin);
        var service = new AccountManagementService(context, new Pbkdf2PasswordHasher(), sessions);

        Assert.True(await service.SetActiveAsync(target.Id, false));

        Assert.False((await context.Users.SingleAsync(user => user.Id == target.Id)).IsActive);
        Assert.True(await service.SetActiveAsync(target.Id, true));
        Assert.False(await service.SetActiveAsync(target.Id, true));
        Assert.True((await context.Users.SingleAsync(user => user.Id == target.Id)).IsActive);
    }

    private static UserSessionService CreateAdministratorSession()
    {
        var sessions = new UserSessionService(TimeProvider.System);
        sessions.Start(new AuthenticationResult(true, Guid.NewGuid(), "admin", UserRole.Administrator));
        return sessions;
    }

    private static UserSessionService CreateAdministratorSession(UserAccount admin)
    {
        var sessions = new UserSessionService(TimeProvider.System);
        sessions.Start(new AuthenticationResult(true, admin.Id, admin.Username, admin.Role));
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
