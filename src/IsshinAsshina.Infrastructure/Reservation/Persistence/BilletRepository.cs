using System;

namespace IsshinAsshina.Infrastructure.Reservations.Persistence;

using IsshinAsshina.Core.Reservations.Abstractions;
using IsshinAsshina.Core.Reservations.Domain;

public class BilletRepository : IBilletRepository
{
    private readonly string _filePath;
    private static readonly object _lock = new();

    public BilletRepository(string? dataFolder = null)
    {
        var folder = dataFolder ?? Path.Combine(AppContext.BaseDirectory, "Data", "Reservations");
        _filePath = Path.Combine(folder, "billets.json");
    }

    public async Task<Billet?> GetByIdAsync(int id)
    {
        var list = await JsonFileStore.LoadAsync<Billet>(_filePath);
        return list.FirstOrDefault(b => b.Id == id);
    }

    public async Task<IEnumerable<Billet>> GetAllAsync()
        => await JsonFileStore.LoadAsync<Billet>(_filePath);

    public async Task<IEnumerable<Billet>> GetByReservationIdAsync(int reservationId)
    {
        var list = await JsonFileStore.LoadAsync<Billet>(_filePath);
        return list.Where(b => b.ReservationId == reservationId);
    }

    public async Task<Billet> AddAsync(Billet billet)
    {
        lock (_lock)
        {
            var list = JsonFileStore.LoadAsync<Billet>(_filePath).GetAwaiter().GetResult();
            billet.Id = list.Count == 0 ? 1 : list.Max(b => b.Id) + 1;
            list.Add(billet);
            JsonFileStore.SaveAsync(_filePath, list).GetAwaiter().GetResult();
        }
        return billet;
    }

    public async Task UpdateAsync(Billet billet)
    {
        lock (_lock)
        {
            var list = JsonFileStore.LoadAsync<Billet>(_filePath).GetAwaiter().GetResult();
            var index = list.FindIndex(b => b.Id == billet.Id);
            if (index >= 0)
            {
                list[index] = billet;
                JsonFileStore.SaveAsync(_filePath, list).GetAwaiter().GetResult();
            }
        }
    }

    public async Task DeleteAsync(int id)
    {
        lock (_lock)
        {
            var list = JsonFileStore.LoadAsync<Billet>(_filePath).GetAwaiter().GetResult();
            list.RemoveAll(b => b.Id == id);
            JsonFileStore.SaveAsync(_filePath, list).GetAwaiter().GetResult();
        }
    }
}
