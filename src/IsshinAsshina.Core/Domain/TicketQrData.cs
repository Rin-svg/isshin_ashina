using System.Globalization;

namespace IsshinAsshina.Core.Domain;

public sealed record TicketQrData(
    Guid ReservationId,
    string TicketNumber,
    string SeatNumber,
    long DepartureUtcTicks)
{
    public string ToPayload() => string.Join(
        '|',
        "ISSIN",
        "v1",
        ReservationId.ToString("N"),
        TicketNumber,
        SeatNumber,
        DepartureUtcTicks.ToString(CultureInfo.InvariantCulture));

    public static bool TryParseSignedPayload(
        string? value,
        out TicketQrData? ticket,
        out string unsignedPayload,
        out string signature)
    {
        ticket = null;
        unsignedPayload = string.Empty;
        signature = string.Empty;
        if (string.IsNullOrWhiteSpace(value) || value.Length > 512)
        {
            return false;
        }

        var parts = value.Split('|');
        if (parts.Length != 7
            || parts[0] != "ISSIN"
            || parts[1] != "v1"
            || !Guid.TryParseExact(parts[2], "N", out var reservationId)
            || string.IsNullOrWhiteSpace(parts[3])
            || parts[3].Length > 80
            || string.IsNullOrWhiteSpace(parts[4])
            || parts[4].Length > 10
            || !long.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out var departureTicks)
            || departureTicks < DateTime.MinValue.Ticks
            || departureTicks > DateTime.MaxValue.Ticks
            || parts[6].Length != 64
            || !parts[6].All(Uri.IsHexDigit))
        {
            return false;
        }

        ticket = new TicketQrData(reservationId, parts[3], parts[4], departureTicks);
        unsignedPayload = ticket.ToPayload();
        signature = parts[6];
        return string.Equals(
            value,
            $"{unsignedPayload}|{signature}",
            StringComparison.Ordinal);
    }
}
