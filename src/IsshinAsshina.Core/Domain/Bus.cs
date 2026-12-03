namespace IsshinAsshina.Core.Domain;

public sealed class Bus
{
    private Bus()
    {
    }

    public Bus(string registration, int seatCapacity)
    {
        Id = Guid.NewGuid();
        Registration = ValidateRegistration(registration);
        SeatCapacity = seatCapacity is >= 4 and <= 100
            ? seatCapacity
            : throw new ArgumentOutOfRangeException(nameof(seatCapacity), "La capacité doit être comprise entre 4 et 100 places.");
        Status = BusStatus.Available;
    }

    public Guid Id { get; private set; }
    public string Registration { get; private set; } = string.Empty;
    public int SeatCapacity { get; private set; }
    public BusStatus Status { get; private set; }
    public DateTimeOffset? MaintenanceDueAtUtc { get; private set; }

    public void SetStatus(BusStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        Status = status;
    }

    public void SetMaintenanceDueAt(DateTimeOffset? maintenanceDueAtUtc)
    {
        if (maintenanceDueAtUtc is { } dueAtUtc && dueAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date de maintenance doit être fournie en UTC.", nameof(maintenanceDueAtUtc));
        }

        MaintenanceDueAtUtc = maintenanceDueAtUtc;
    }

    private static string ValidateRegistration(string registration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(registration);
        var value = registration.Trim().ToUpperInvariant();
        if (value.Length > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(registration), "L'immatriculation ne peut dépasser 20 caractères.");
        }

        return value;
    }
}
