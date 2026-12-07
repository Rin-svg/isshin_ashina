namespace IsshinAsshina.Core.Domain;

public sealed class ReservationPayment
{
    private ReservationPayment()
    {
    }

    public ReservationPayment(
        Guid reservationId,
        decimal amount,
        PaymentMethod method,
        DateTimeOffset processedAtUtc)
    {
        if (reservationId == Guid.Empty)
        {
            throw new ArgumentException("La réservation est obligatoire.", nameof(reservationId));
        }

        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Le paiement doit être positif.");
        }

        if (!Enum.IsDefined(method))
        {
            throw new ArgumentOutOfRangeException(nameof(method));
        }

        if (processedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date de paiement doit être fournie en UTC.", nameof(processedAtUtc));
        }

        Id = Guid.NewGuid();
        ReservationId = reservationId;
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        Method = method;
        ProcessedAtUtc = processedAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid ReservationId { get; private set; }
    public decimal Amount { get; private set; }
    public PaymentMethod Method { get; private set; }
    public DateTimeOffset ProcessedAtUtc { get; private set; }
}
