using IsshinAsshina.Core.Domain;
using IsshinAsshina.Core.Services;

namespace IsshinAsshina.Core.Tests;

public sealed class ScheduleValidatorTests
{
    [Fact]
    public void HasBusConflict_ReturnsTrueForOverlappingDeparturesOnSameBus()
    {
        var busId = Guid.NewGuid();
        var existing = CreateDeparture(busId, 8, 10);
        var candidate = CreateDeparture(busId, 9, 11);

        Assert.True(ScheduleValidator.HasBusConflict(candidate, [existing]));
    }

    [Fact]
    public void HasBusConflict_AllowsAdjacentDepartures()
    {
        var busId = Guid.NewGuid();
        var existing = CreateDeparture(busId, 8, 10);
        var candidate = CreateDeparture(busId, 10, 12);

        Assert.False(ScheduleValidator.HasBusConflict(candidate, [existing]));
    }

    [Fact]
    public void HasBusConflict_AllowsDifferentBuses()
    {
        var existing = CreateDeparture(Guid.NewGuid(), 8, 10);
        var candidate = CreateDeparture(Guid.NewGuid(), 9, 11);

        Assert.False(ScheduleValidator.HasBusConflict(candidate, [existing]));
    }

    private static Departure CreateDeparture(Guid busId, int startHour, int endHour)
    {
        var start = new DateTimeOffset(2026, 1, 1, startHour, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 1, 1, endHour, 0, 0, TimeSpan.Zero);
        return new Departure(Guid.NewGuid(), busId, start, end);
    }
}
