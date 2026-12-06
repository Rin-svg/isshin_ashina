namespace IsshinAsshina.Core.Domain;

public sealed class ReservationRefund
{
    private ReservationRefund()
    {
    }

    public ReservationRefund(Guid reservationId, decimal amount, DateTimeOffset processedAtUtc)
    {
        if (reservationId == Guid.Empty)
        {
            throw new ArgumentException("La réservation est obligatoire.", nameof(reservationId));
        }

        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Le montant du remboursement doit être positif.");
        }

        if (processedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date de remboursement doit être fournie en UTC.", nameof(processedAtUtc));
        }

        ReservationId = reservationId;
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        ProcessedAtUtc = processedAtUtc;
    }

    public Guid ReservationId { get; private set; }
    public decimal Amount { get; private set; }
    public DateTimeOffset ProcessedAtUtc { get; private set; }

    public void AddAmount(decimal amount, DateTimeOffset processedAtUtc)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Le remboursement doit être positif.");
        }

        if (processedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date de remboursement doit être fournie en UTC.", nameof(processedAtUtc));
        }

        Amount = decimal.Round(Amount + amount, 2, MidpointRounding.AwayFromZero);
        ProcessedAtUtc = processedAtUtc;
    }
}
