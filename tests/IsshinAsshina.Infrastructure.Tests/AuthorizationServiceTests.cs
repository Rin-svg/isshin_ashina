using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Security;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class AuthorizationServiceTests
{
    [Theory]
    [InlineData(UserRole.Administrator)]
    [InlineData(UserRole.Cashier)]
    [InlineData(UserRole.Controller)]
    public void RequireRole_AllowsEveryDefinedRoleWhenExplicitlyAuthorized(UserRole role)
    {
        var service = CreateService(role);

        service.RequireRole(role);

        Assert.True(service.IsInRole(role));
    }

    [Fact]
    public void RequireRole_RejectsControllerForAdministratorAndCashierOperations()
    {
        var service = CreateService(UserRole.Controller);

        Assert.False(service.IsInRole(UserRole.Administrator, UserRole.Cashier));
        Assert.Throws<UnauthorizedAccessException>(
            () => service.RequireRole(UserRole.Administrator, UserRole.Cashier));
    }

    [Fact]
    public void RequireRole_RejectsClosedSession()
    {
        var session = new UserSessionService(TimeProvider.System);
        var service = new AuthorizationService(session);

        Assert.False(service.IsInRole(UserRole.Administrator));
        Assert.Throws<UnauthorizedAccessException>(
            () => service.RequireRole(UserRole.Administrator));
    }

    private static AuthorizationService CreateService(UserRole role)
    {
        var session = new UserSessionService(TimeProvider.System);
        session.Start(new AuthenticationResult(true, Guid.NewGuid(), "test", role));
        return new AuthorizationService(session);
    }
}
