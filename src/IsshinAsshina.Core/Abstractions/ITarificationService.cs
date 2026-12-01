using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface ITarificationService
{
    decimal Calculate(TravelClass travelClass, decimal surcharge, decimal discount);
}
