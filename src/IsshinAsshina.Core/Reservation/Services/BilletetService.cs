using System;
namespace IsshinAsshina.Core.Reservations.Services;

using IsshinAsshina.Core.Reservations.Abstractions;
using IsshinAsshina.Core.Reservations.Domain;

public class BilletService
{
    private readonly IBilletRepository _repository;

    public BilletService(IBilletRepository repository)
    {
        _repository = repository;
    }

    public async Task<Billet?> GetByIdAsync(int id)
        => await _repository.GetByIdAsync(id);

    public async Task<IEnumerable<Billet>> GetAllAsync()
        => await _repository.GetAllAsync();

    public async Task<IEnumerable<Billet>> GetByReservationIdAsync(int reservationId)
        => await _repository.GetByReservationIdAsync(reservationId);

    public async Task<Billet> CreateAsync(
        int reservationId,
        string nomPassager,
        int numeroSiege,
        int busId,
        decimal prix)
    {
        var billet = new Billet
        {
            ReservationId = reservationId,
            NumeroBillet = GenerateNumeroBillet(),
            NomPassager = nomPassager,
            NumeroSiege = numeroSiege,
            BusId = busId,
            Prix = prix,
            DateEmission = DateTime.UtcNow
        };

        return await _repository.AddAsync(billet);
    }

    public async Task UpdateAsync(Billet billet)
        => await _repository.UpdateAsync(billet);

    public async Task DeleteAsync(int id)
        => await _repository.DeleteAsync(id);

    private static string GenerateNumeroBillet()
    {
        // Format simple : BT-YYYYMMDD-XXXX
        var date = DateTime.UtcNow.ToString("yyyyMMdd");
        var random = Random.Shared.Next(1000, 9999);
        return $"BT-{date}-{random}";
    }
}
