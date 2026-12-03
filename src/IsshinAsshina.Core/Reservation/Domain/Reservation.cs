using System;
namespace IsshinAsshina.Core.Reservations.Domain;

public class Reservation    
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public int TrajetId { get; set; }
    public DateTime DateReservation { get; set; }
    public int NombrePlaces { get; set; }
    public string Statut { get; set; } = "EnAttente"; // EnAttente, Confirmée, Annulée
    public decimal PrixTotal { get; set; }
}
