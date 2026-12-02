using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Services;

public static class ScheduleValidator
{
    public static bool HasBusConflict(Departure candidate, IEnumerable<Departure> scheduledDepartures)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(scheduledDepartures);

        return scheduledDepartures.Any(existing =>
            existing.Id != candidate.Id
            && existing.BusId == candidate.BusId
            && candidate.DepartureAt < existing.ArrivalAt
            && existing.DepartureAt < candidate.ArrivalAt);
    }
}
