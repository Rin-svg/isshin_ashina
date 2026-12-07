using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class FirstRunSetupServiceTests
{
    [Fact]
    public async Task CreateInitialAdministratorAsync_CreatesOnlyAnAdministratorWithHashedPassword()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var hasher = new Pbkdf2PasswordHasher();
        var service = new FirstRunSetupService(context, hasher);

        Assert.True(await service.IsSetupRequiredAsync());
        Assert.True(await service.CreateInitialAdministratorAsync(
            " admin ",
            "a long initial password",
            "admin@example.com"));
        Assert.False(await service.IsSetupRequiredAsync());
        Assert.False(await service.CreateInitialAdministratorAsync(
            "second-admin",
            "another long password",
            "other@example.com"));

        var administrator = await context.Users.SingleAsync();
        Assert.Equal("admin", administrator.Username);
        Assert.Equal("admin@example.com", administrator.Email);
        Assert.Equal(UserRole.Administrator, administrator.Role);
        Assert.NotEqual("a long initial password", administrator.PasswordHash);
        Assert.True(hasher.Verify("a long initial password", administrator.PasswordHash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    public async Task CreateInitialAdministratorAsync_RejectsWeakPassword(string password)
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var service = new FirstRunSetupService(context, new Pbkdf2PasswordHasher());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => service.CreateInitialAdministratorAsync("admin", password, "admin@example.com"));
    }

    [Fact]
    public async Task CreateInitialAdministratorAsync_RejectsWhitespaceUsername()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var service = new FirstRunSetupService(context, new Pbkdf2PasswordHasher());

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.CreateInitialAdministratorAsync("  ", "a long initial password", "admin@example.com"));
    }

    [Fact]
    public async Task CreateInitialAdministratorAsync_RejectsInvalidEmail()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var service = new FirstRunSetupService(context, new Pbkdf2PasswordHasher());

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.CreateInitialAdministratorAsync(
                "admin",
                "a long initial password",
                "not-an-email"));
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
