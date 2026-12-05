namespace OpenCiv2.Core.City;

public sealed record ProductionAdviceText(string? Title, string Body);

/// <summary>P06 advice prose selected after the actual A02 recommendation, using its live name.</summary>
public interface IProductionAdviceText
{
    ProductionAdviceText? Read(bool military, string productionName, bool wonder);
}
