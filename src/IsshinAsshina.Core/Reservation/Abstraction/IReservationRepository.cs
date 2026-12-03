using ReservationEntity = IsshinAsshina.Core.Reservation.Domain.Reservation;

namespace IsshinAsshina.Core.Reservation.Abstraction;

public interface IReservationRepository
{
    Task<ReservationEntity?> GetByIdAsync(int id);
    Task<IEnumerable<ReservationEntity>> GetAllAsync();
    Task<ReservationEntity> AddAsync(ReservationEntity reservation);
    Task UpdateAsync(ReservationEntity reservation);
    Task DeleteAsync(int id);
}
