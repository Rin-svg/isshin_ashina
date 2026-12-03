using System;
using IsshinAsshina.Core.Reservation.Domain;

namespace IsshinAsshina.Core.Reservations.Abstractions;

using IsshinAsshina.Core.Reservations.Domain;

public interface IReservationRepository
{
    Task<Reservation?> GetByIdAsync(int id);
    Task<IEnumerable<Reservation>> GetAllAsync();
    Task<Reservation> AddAsync(Reservation reservation);
    Task UpdateAsync(Reservation reservation);
    Task DeleteAsync(int id);
}
