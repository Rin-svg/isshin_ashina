using IsshinAsshina.App.ViewModels;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IsshinAsshina.App.Tests;

public sealed class MainWindowViewModelRoleTests
{
    [Theory]
    [InlineData(UserRole.Administrator, true, true, true, true, true)]
    [InlineData(UserRole.Cashier, false, true, true, false, true)]
    [InlineData(UserRole.Controller, false, true, false, true, false)]
    public async Task LoginAsync_ExposesOnlyRoleCapabilities(
        UserRole role,
        bool canManageFleet,
        bool canManageReservations,
        bool canSellTickets,
        bool canBoardPassengers,
        bool canManageReservationPayments)
    {
        var services = new ServiceCollection();
        services.AddScoped<IAuthService>(_ => new SuccessfulAuthService(role));
        using var provider = services.BuildServiceProvider();
        var sessions = new UserSessionService(TimeProvider.System);
        var viewModel = new MainWindowViewModel(
            provider.GetRequiredService<IServiceScopeFactory>(),
            sessions,
            NullLogger<MainWindowViewModel>.Instance)
        {
            Username = "operator"
        };

        await viewModel.LoginAsync("password");

        Assert.True(viewModel.IsAuthenticated);
        Assert.Equal(canManageFleet, viewModel.CanManageFleet);
        Assert.Equal(canManageReservations, viewModel.CanManageReservations);
        Assert.Equal(canSellTickets, viewModel.CanSellTickets);
        Assert.Equal(canBoardPassengers, viewModel.CanBoardPassengers);
        Assert.Equal(canManageReservationPayments, viewModel.CanManageReservationPayments);
        Assert.Equal(role == UserRole.Administrator, viewModel.CanManageAccounts);
    }

    private sealed class SuccessfulAuthService(UserRole role) : IAuthService
    {
        public Task<AuthenticationResult> AuthenticateAsync(
            string username,
            string password,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(AuthenticationResult.Authenticated(
                new UserAccount(username, "hash", role)));
    }
}
