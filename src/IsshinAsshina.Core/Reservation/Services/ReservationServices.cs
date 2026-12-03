using System;

namespace IsshinAsshina.Core.Reservation.Services;

using IsshinAsshina.Core.Reservation.Abstraction;
using IsshinAsshina.Core.Reservation.Domain;
using ReservationEntity = IsshinAsshina.Core.Reservation.Domain.Reservation;

public class ReservationService
{
    private readonly IReservationRepository _repository;

    public ReservationService(IReservationRepository repository)
    {
        _repository = repository;
    }

    public async Task<ReservationEntity?> GetByIdAsync(int id)
        => await _repository.GetByIdAsync(id);

    public async Task<IEnumerable<ReservationEntity>> GetAllAsync()
        => await _repository.GetAllAsync();

    public async Task<ReservationEntity> CreateAsync(int clientId, int trajetId, int nombrePlaces, decimal prixTotal)
    {
        var reservation = new ReservationEntity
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

    public async Task UpdateAsync(ReservationEntity reservation)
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
