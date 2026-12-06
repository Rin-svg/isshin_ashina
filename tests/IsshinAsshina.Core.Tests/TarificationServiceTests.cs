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

    [Fact]
    public void GetFareAt_AppliesPromotionOnlyInsideItsUtcWindow()
    {
        var start = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);
        var travelClass = new TravelClass(
            "Promotion",
            10000m,
            promotionDiscountPercent: 20,
            promotionStartsAtUtc: start,
            promotionEndsAtUtc: start.AddHours(1));

        Assert.Equal(8000m, travelClass.GetFareAt(start));
        Assert.Equal(10000m, travelClass.GetFareAt(start.AddHours(1)));
    }

    [Fact]
    public void Promotion_RejectsInvalidPercentageOrUtcWindow()
    {
        var start = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TravelClass("Promotion", 10000m, promotionDiscountPercent: 95,
                promotionStartsAtUtc: start, promotionEndsAtUtc: start.AddHours(1)));
        Assert.Throws<ArgumentException>(() =>
            new TravelClass("Promotion", 10000m, promotionDiscountPercent: 10,
                promotionStartsAtUtc: start, promotionEndsAtUtc: start));
    }
}
