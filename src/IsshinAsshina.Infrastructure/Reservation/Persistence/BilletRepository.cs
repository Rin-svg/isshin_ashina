using System;

namespace IsshinAsshina.Infrastructure.Reservations.Persistence;

using IsshinAsshina.Core.Reservations.Abstractions;
using IsshinAsshina.Core.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

public class BilletRepository : IBilletRepository
{
    private readonly ReservationDbContext _context;

    public BilletRepository(ReservationDbContext context)
    {
        _context = context;
    }

    public async Task<Billet?> GetByIdAsync(int id)
        => await _context.Billets.FindAsync(id);

    public async Task<IEnumerable<Billet>> GetAllAsync()
        => await _context.Billets.ToListAsync();

    public async Task<IEnumerable<Billet>> GetByReservationIdAsync(int reservationId)
        => await _context.Billets.Where(b => b.ReservationId == reservationId).ToListAsync();

    public async Task<Billet> AddAsync(Billet billet)
    {
        _context.Billets.Add(billet);
        await _context.SaveChangesAsync();
        return billet;
    }

    public async Task UpdateAsync(Billet billet)
    {
        _context.Billets.Update(billet);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var entity = await _context.Billets.FindAsync(id);
        if (entity is null) return;
        _context.Billets.Remove(entity);
        await _context.SaveChangesAsync();
    }
}
