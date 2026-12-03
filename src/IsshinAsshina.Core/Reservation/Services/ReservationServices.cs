using System;

namespace IsshinAsshina.Core.Reservations.Services;

using IsshinAsshina.Core.Reservations.Abstractions;
using IsshinAsshina.Core.Reservations.Domain;

public class ReservationService
{
    private readonly IReservationRepository _repository;

    public ReservationService(IReservationRepository repository)
    {
        _repository = repository;
    }

    public async Task<Reservation?> GetByIdAsync(int id)
        => await _repository.GetByIdAsync(id);

    public async Task<IEnumerable<Reservation>> GetAllAsync()
        => await _repository.GetAllAsync();

    public async Task<Reservation> CreateAsync(int clientId, int trajetId, int nombrePlaces, decimal prixTotal)
    {
        var reservation = new Reservation
        {
            ClientId = clientId,
            TrajetId = trajetId,
            DateReservation = DateTime.UtcNow,
            NombrePlaces = nombrePlaces,
            PrixTotal = prixTotal,
            Statut = "EnAttente"
        };

        return await _repository.AddAsync(reservation);
    }

    public async Task UpdateAsync(Reservation reservation)
        => await _repository.UpdateAsync(reservation);

    public async Task DeleteAsync(int id)
        => await _repository.DeleteAsync(id);

    public async Task ConfirmerAsync(int id)
    {
        var reservation = await _repository.GetByIdAsync(id);
        if (reservation is null) return;

        reservation.Statut = "Confirmée";
        await _repository.UpdateAsync(reservation);
    }

    public async Task AnnulerAsync(int id)
    {
        var reservation = await _repository.GetByIdAsync(id);
        if (reservation is null) return;

        reservation.Statut = "Annulée";
        await _repository.UpdateAsync(reservation);
    }
}
}
