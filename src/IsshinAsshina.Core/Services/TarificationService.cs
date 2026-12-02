using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Services;

public sealed class TarificationService : ITarificationService
{
    public decimal Calculate(TravelClass travelClass, decimal surcharge, decimal discount)
    {
        ArgumentNullException.ThrowIfNull(travelClass);
        if (surcharge < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(surcharge), "La majoration ne peut pas être négative.");
        }

        if (discount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(discount), "La remise ne peut pas être négative.");
        }

        if (discount > travelClass.BaseFare + surcharge)
        {
            throw new ArgumentOutOfRangeException(nameof(discount), "La remise ne peut pas dépasser le montant avant remise.");
        }

        return decimal.Round(travelClass.BaseFare + surcharge - discount, 2, MidpointRounding.AwayFromZero);
    }
}
