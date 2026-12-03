using IsshinAsshina.Core.Reservations.Domain;

namespace IsshinAsshina.Core.Reservations.Abstractions;

public interface IBilletRepository
{
    Task<Billet?> GetByIdAsync(int id);
    Task<IEnumerable<Billet>> GetAllAsync();
    Task<IEnumerable<Billet>> GetByReservationIdAsync(int reservationId);
    Task<Billet> AddAsync(Billet billet);
    Task UpdateAsync(Billet billet);
    Task DeleteAsync(int id);
}
