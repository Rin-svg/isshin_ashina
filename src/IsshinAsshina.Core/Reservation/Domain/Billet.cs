using System;
namespace IsshinAsshina.Core.Reservations.Domain;

public class Billet
{
    public int Id { get; set; }
    public int ReservationId { get; set; }
    public string NumeroBillet { get; set; } = string.Empty;
    public string NomPassager { get; set; } = string.Empty;
    public int NumeroSiege { get; set; }
    public int BusId { get; set; }
    public decimal Prix { get; set; }
    public DateTime DateEmission { get; set; }
}
