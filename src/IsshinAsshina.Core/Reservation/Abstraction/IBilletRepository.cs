using System;
using IsshinAsshina.Core.Reservation.Domain;


namespace IsshinAsshina.Core.Reservations.Abstractions;

using IsshinAsshina.Core.Reservations.Domain;

public interface IBilletRepository
{
    Task<Billet?> GetByIdAsync(int id);
    Task<IEnumerable<Billet>> GetAllAsync();
    Task<IEnumerable<Billet>> GetByReservationIdAsync(int reservationId);
    Task<Billet> AddAsync(Billet billet);
    Task UpdateAsync(Billet billet);
    Task DeleteAsync(int id);
}
