using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure;

public sealed class TravelClassManagementService(
    IsshinDbContext context,
    IAuthorizationService authorizationService,
    IAuditTrail auditTrail) : ITravelClassManagementService
{
    public async Task<IReadOnlyList<TravelClassListItem>> GetTravelClassesAsync(
        CancellationToken cancellationToken = default)
    {
        authorizationService.RequireRole(UserRole.Administrator);
        return await context.TravelClasses
            .AsNoTracking()
            .OrderBy(travelClass => travelClass.Name)
            .Select(travelClass => new TravelClassListItem(
                travelClass.Id,
                travelClass.Name,
                travelClass.BaseFare,
                travelClass.Category,
                travelClass.IncludedBaggageKg,
                travelClass.PromotionDiscountPercent,
                travelClass.PromotionStartsAtUtc,
                travelClass.PromotionEndsAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<Guid> AddTravelClassAsync(
        string name,
        decimal baseFare,
        CancellationToken cancellationToken = default,
        TicketCategory category = TicketCategory.Standard,
        int includedBaggageKg = 0,
        int? promotionDiscountPercent = null,
        DateTimeOffset? promotionStartsAtUtc = null,
        DateTimeOffset? promotionEndsAtUtc = null)
    {
        authorizationService.RequireRole(UserRole.Administrator);
        var travelClass = new TravelClass(
            name,
            baseFare,
            category,
            includedBaggageKg,
            promotionDiscountPercent,
            promotionStartsAtUtc,
            promotionEndsAtUtc);
        await EnsureNameIsAvailableAsync(travelClass.Name, null, cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.TravelClasses.Add(travelClass);
        await context.SaveChangesAsync(cancellationToken);
        await auditTrail.AppendAsync(
            "travel-class.created",
            "TravelClass",
            travelClass.Id.ToString("N"),
            cancellationToken: cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return travelClass.Id;
    }

    public async Task UpdateTravelClassAsync(
        Guid travelClassId,
        string name,
        decimal baseFare,
        CancellationToken cancellationToken = default,
        TicketCategory category = TicketCategory.Standard,
        int includedBaggageKg = 0,
        int? promotionDiscountPercent = null,
        DateTimeOffset? promotionStartsAtUtc = null,
        DateTimeOffset? promotionEndsAtUtc = null)
    {
        authorizationService.RequireRole(UserRole.Administrator);
        var travelClass = await context.TravelClasses
            .SingleOrDefaultAsync(candidate => candidate.Id == travelClassId, cancellationToken)
            ?? throw new KeyNotFoundException("La classe de voyage demandée n'existe pas.");
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var normalizedName = name.Trim();
        await EnsureNameIsAvailableAsync(normalizedName, travelClassId, cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        travelClass.Update(
            name,
            baseFare,
            category,
            includedBaggageKg,
            promotionDiscountPercent,
            promotionStartsAtUtc,
            promotionEndsAtUtc);
        await context.SaveChangesAsync(cancellationToken);
        await auditTrail.AppendAsync(
            "travel-class.updated",
            "TravelClass",
            travelClass.Id.ToString("N"),
            cancellationToken: cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteTravelClassAsync(
        Guid travelClassId,
        CancellationToken cancellationToken = default)
    {
        authorizationService.RequireRole(UserRole.Administrator);
        var travelClass = await context.TravelClasses
            .SingleOrDefaultAsync(candidate => candidate.Id == travelClassId, cancellationToken)
            ?? throw new KeyNotFoundException("La classe de voyage demandée n'existe pas.");
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.TravelClasses.Remove(travelClass);
        await context.SaveChangesAsync(cancellationToken);
        await auditTrail.AppendAsync(
            "travel-class.deleted",
            "TravelClass",
            travelClass.Id.ToString("N"),
            cancellationToken: cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task EnsureNameIsAvailableAsync(
        string? normalizedName,
        Guid? exceptId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedName);
        var duplicateExists = await context.TravelClasses.AnyAsync(
            candidate => candidate.Name == normalizedName
                && (exceptId == null || candidate.Id != exceptId.Value),
            cancellationToken);
        if (duplicateExists)
        {
            throw new InvalidOperationException("Une classe de voyage porte déjà ce nom.");
        }
    }
}
