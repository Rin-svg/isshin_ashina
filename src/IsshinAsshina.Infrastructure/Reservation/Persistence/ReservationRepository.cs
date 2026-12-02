using System;

namespace IsshinAsshina.Infrastructure.Reservations.Persistence;

using IsshinAsshina.Core.Reservations.Abstractions;
using IsshinAsshina.Core.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

public class ReservationRepository : IReservationRepository
{
    private readonly ReservationDbContext _context;

    public ReservationRepository(ReservationDbContext context)
    {
        _context = context;
    }

    public async Task<Reservation?> GetByIdAsync(int id)
        => await _context.Reservations.FindAsync(id);

    public async Task<IEnumerable<Reservation>> GetAllAsync()
        => await _context.Reservations.ToListAsync();

    public async Task<Reservation> AddAsync(Reservation reservation)
    {
        _context.Reservations.Add(reservation);
        await _context.SaveChangesAsync();
        return reservation;
    }

    public async Task UpdateAsync(Reservation reservation)
    {
        _context.Reservations.Update(reservation);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var entity = await _context.Reservations.FindAsync(id);
        if (entity is null) return;
        _context.Reservations.Remove(entity);
        await _context.SaveChangesAsync();
    }
}
