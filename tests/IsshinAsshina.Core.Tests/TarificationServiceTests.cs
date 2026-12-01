using IsshinAsshina.Core.Domain;
using IsshinAsshina.Core.Services;

namespace IsshinAsshina.Core.Tests;

public sealed class TarificationServiceTests
{
    private readonly TarificationService _service = new();

    [Fact]
    public void Calculate_AddsSurchargeAndSubtractsDiscount()
    {
        var travelClass = new TravelClass("VIP", 12500m);

        var amount = _service.Calculate(travelClass, 1500m, 500m);

        Assert.Equal(13500m, amount);
    }

    [Fact]
    public void Calculate_RoundsToTwoDecimalsAwayFromZero()
    {
        var travelClass = new TravelClass("Simple", 10.005m);

        var amount = _service.Calculate(travelClass, 0m, 0m);

        Assert.Equal(10.01m, amount);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 11)]
    public void Calculate_RejectsInvalidAdjustments(decimal surcharge, decimal discount)
    {
        var travelClass = new TravelClass("Simple", 10m);

        Assert.Throws<ArgumentOutOfRangeException>(() => _service.Calculate(travelClass, surcharge, discount));
    }

    [Fact]
    public void Calculate_RejectsNullClass()
    {
        Assert.Throws<ArgumentNullException>(() => _service.Calculate(null!, 0m, 0m));
    }
}
