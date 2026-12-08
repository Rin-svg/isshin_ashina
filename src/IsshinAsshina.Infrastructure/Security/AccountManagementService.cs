using System.Text;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Invoices;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class AccountManagementService(
    IsshinDbContext context,
    IUserPasswordHasher passwordHasher,
    IUserSessionService sessionService) : IAccountManagementService
{
    public async Task<IReadOnlyList<ManagedAccount>> GetAccountsAsync(
        CancellationToken cancellationToken = default)
    {
        if (sessionService.Current?.Role != UserRole.Administrator)
        {
            return [];
        }

        return await context.Users
            .OrderBy(user => user.Username)
            .Select(user => new ManagedAccount(
                user.Id,
                user.Username,
                user.Email,
                user.Role,
                user.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> CreateAsync(
        string username,
        string password,
        string email,
        UserRole role,
        CancellationToken cancellationToken = default)
    {
        if (sessionService.Current?.Role != UserRole.Administrator)
        {
            return false;
        }

        if (role is not (UserRole.Administrator or UserRole.Cashier or UserRole.Controller))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentNullException.ThrowIfNull(password);

        var normalizedUsername = username.Trim();
        if (normalizedUsername.Length is 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(username));
        }

        if (password.Length < 12 || Encoding.UTF8.GetByteCount(password) > 1024)
        {
            throw new ArgumentOutOfRangeException(nameof(password));
        }

        var normalizedEmail = InvoiceEmailService.ParseEmailAddress(email, nameof(email));
        if (await context.Users.AnyAsync(
                user => user.Username == normalizedUsername,
                cancellationToken))
        {
            return false;
        }

        context.Users.Add(new UserAccount(
            normalizedUsername,
            passwordHasher.Hash(password),
            role,
            normalizedEmail));
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> UpdateAsync(
        Guid accountId,
        string username,
        string? email,
        UserRole role,
        string? password,
        CancellationToken cancellationToken = default)
    {
        var session = sessionService.Current;
        if (session?.Role != UserRole.Administrator)
        {
            return false;
        }

        if (role is not (UserRole.Administrator or UserRole.Cashier or UserRole.Controller))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        var normalizedUsername = username.Trim();
        if (normalizedUsername.Length > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(username));
        }

        var normalizedEmail = string.IsNullOrWhiteSpace(email)
            ? null
            : InvoiceEmailService.ParseEmailAddress(email, nameof(email));
        var hasPassword = !string.IsNullOrEmpty(password);
        if (hasPassword && (password!.Length < 12 || Encoding.UTF8.GetByteCount(password) > 1024))
        {
            throw new ArgumentOutOfRangeException(nameof(password));
        }

        var account = await context.Users.SingleOrDefaultAsync(
            user => user.Id == accountId && user.IsActive,
            cancellationToken);
        if (account is null || (account.Id == session.UserId && role != UserRole.Administrator))
        {
            return false;
        }

        if (await context.Users.AnyAsync(
                user => user.Id != accountId && user.Username == normalizedUsername,
                cancellationToken))
        {
            return false;
        }

        if (account.Role == UserRole.Administrator
            && role != UserRole.Administrator
            && await context.Users.CountAsync(
                user => user.IsActive && user.Role == UserRole.Administrator,
                cancellationToken) <= 1)
        {
            return false;
        }

        var revokeSessions = account.Role != role || hasPassword;
        account.UpdateProfile(normalizedUsername, normalizedEmail, role);
        if (hasPassword)
        {
            account.UpdatePasswordHash(passwordHasher.Hash(password!));
        }

        await context.SaveChangesAsync(cancellationToken);
        if (revokeSessions)
        {
            sessionService.RevokeUserSessions(accountId);
        }

        return true;
    }

    public async Task<bool> SetActiveAsync(
        Guid accountId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var session = sessionService.Current;
        if (session?.Role != UserRole.Administrator || accountId == session.UserId && !isActive)
        {
            return false;
        }

        var account = await context.Users.SingleOrDefaultAsync(
            user => user.Id == accountId,
            cancellationToken);
        if (account is null || account.IsActive == isActive)
        {
            return false;
        }

        if (!isActive
            && account.Role == UserRole.Administrator
            && await context.Users.CountAsync(
                user => user.IsActive && user.Role == UserRole.Administrator,
                cancellationToken) <= 1)
        {
            return false;
        }

        if (isActive)
        {
            account.Activate();
        }
        else
        {
            account.Deactivate();
        }

        await context.SaveChangesAsync(cancellationToken);
        if (!isActive)
        {
            sessionService.RevokeUserSessions(accountId);
        }

        return true;
    }

    public async Task<bool> UpdateCurrentEmailAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        var session = sessionService.Current;
        if (session?.Role != UserRole.Administrator)
        {
            return false;
        }

        var normalizedEmail = InvoiceEmailService.ParseEmailAddress(email, nameof(email));
        var account = await context.Users.SingleOrDefaultAsync(
            user => user.Id == session.UserId && user.IsActive && user.Role == UserRole.Administrator,
            cancellationToken);
        if (account is null)
        {
            return false;
        }

        account.UpdateEmail(normalizedEmail);
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
