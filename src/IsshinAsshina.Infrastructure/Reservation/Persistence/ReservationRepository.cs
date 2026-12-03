using System;

namespace IsshinAsshina.Infrastructure.Reservation.Persistence;

using IsshinAsshina.Core.Reservation.Abstraction;
using ReservationEntity = IsshinAsshina.Core.Reservation.Domain.Reservation;

public class ReservationRepository : IReservationRepository
{
    private readonly string _filePath;
    private static readonly object _lock = new();

    public ReservationRepository(string? dataFolder = null)
    {
        var folder = dataFolder ?? Path.Combine(AppContext.BaseDirectory, "Data", "Reservations");
        _filePath = Path.Combine(folder, "reservations.json");
    }

    public async Task<ReservationEntity?> GetByIdAsync(int id)
    {
        var list = await JsonFileStore.LoadAsync<ReservationEntity>(_filePath);
        return list.FirstOrDefault(r => r.Id == id);
    }

    public async Task<IEnumerable<ReservationEntity>> GetAllAsync()
        => await JsonFileStore.LoadAsync<ReservationEntity>(_filePath);

    public async Task<ReservationEntity> AddAsync(ReservationEntity reservation)
    {
        lock (_lock)
        {
            var list = JsonFileStore.LoadAsync<ReservationEntity>(_filePath).GetAwaiter().GetResult();
            reservation.Id = list.Count == 0 ? 1 : list.Max(r => r.Id) + 1;
            list.Add(reservation);
            JsonFileStore.SaveAsync(_filePath, list).GetAwaiter().GetResult();
        }
        return reservation;
    }

    public async Task UpdateAsync(ReservationEntity reservation)
    {
        lock (_lock)
        {
            var list = JsonFileStore.LoadAsync<ReservationEntity>(_filePath).GetAwaiter().GetResult();
            var index = list.FindIndex(r => r.Id == reservation.Id);
            if (index >= 0)
            {
                list[index] = reservation;
                JsonFileStore.SaveAsync(_filePath, list).GetAwaiter().GetResult();
            }
        }
    }

    public async Task DeleteAsync(int id)
    {
        lock (_lock)
        {
            var list = JsonFileStore.LoadAsync<ReservationEntity>(_filePath).GetAwaiter().GetResult();
            list.RemoveAll(r => r.Id == id);
            JsonFileStore.SaveAsync(_filePath, list).GetAwaiter().GetResult();
        }
    }
}
