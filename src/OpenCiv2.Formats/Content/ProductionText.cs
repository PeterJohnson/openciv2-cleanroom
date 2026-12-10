namespace OpenCiv2.Formats.Content;

public enum ProductionTextKind
{
    Choose,
    Option,
    OptionExpired,
    Change,
    ChangeProduction,
    PurchaseDisorder,
    PurchaseInsufficient,
    Purchase,
    Buy,
    Sell,
    SellImprovement,
    Cancel,
    Close,
    Abandon,
    KeepCity,
    AbandonCity,
    CargoLoad,
    CargoReportLabel,
    CargoMenu,
    CargoConfirm,
    CargoLoadConfirm,
    CargoAgain,
    CargoFood,
    CargoEmpty,
    CargoRow,
    CargoRowNationality,
    CargoDemand,
    CargoSupply,
    CargoBack,
    ShipStructural,
    ShipPropulsion,
    ShipFuel,
    ShipHabitation,
    ShipLifeSupport,
    ShipSolarEnergy,
    ShipCount,
    ShipComponent,
    ShipModule,
    ShipFull
}
public sealed record ProductionTextValues(string? Adjective = null, string? City = null, string? Name = null, string? Number = null, string? Percent = null, string? Previous = null, string? Price = null, string? Size = null, string? Stock = null, string? Text = null, string? Treasury = null, string? Turns = null, string? Unit = null);
/// <summary>Selected production transactions, cargo and spaceship-part choices.</summary>
public sealed class NativeProductionText(ResolvedPack pack)
{
    public const int MaximumCharacters = 65_536;
    private readonly Dictionary<ProductionTextKind, NativeTextFragments> prepared = [];
    public string Read(ProductionTextKind kind, ProductionTextValues values)
    {
        (string suffix, string[] parameters) = kind switch
        {
            ProductionTextKind.Choose => ("choose", new string[] { "city" }),
            ProductionTextKind.Option => ("option", new string[] { "turns", "stock" }),
            ProductionTextKind.OptionExpired => ("option-expired", new string[] { "turns", "stock" }),
            ProductionTextKind.Change => ("change", new string[] { "previous", "name", "percent", "stock" }),
            ProductionTextKind.ChangeProduction => ("change-production", new string[] { }),
            ProductionTextKind.PurchaseDisorder => ("purchase-disorder", new string[] { }),
            ProductionTextKind.PurchaseInsufficient => ("purchase-insufficient", new string[] { "name", "price", "treasury" }),
            ProductionTextKind.Purchase => ("purchase", new string[] { "name", "price", "treasury" }),
            ProductionTextKind.Buy => ("buy", new string[] { }),
            ProductionTextKind.Sell => ("sell", new string[] { "name", "price" }),
            ProductionTextKind.SellImprovement => ("sell-improvement", new string[] { }),
            ProductionTextKind.Cancel => ("cancel", new string[] { }),
            ProductionTextKind.Close => ("close", new string[] { }),
            ProductionTextKind.Abandon => ("abandon", new string[] { "city", "unit" }),
            ProductionTextKind.KeepCity => ("keep-city", new string[] { }),
            ProductionTextKind.AbandonCity => ("abandon-city", new string[] { }),
            ProductionTextKind.CargoLoad => ("cargo-load", new string[] { "name" }),
            ProductionTextKind.CargoReportLabel => ("cargo-report-label", new string[] { "name" }),
            ProductionTextKind.CargoMenu => ("cargo-menu", new string[] { "city" }),
            ProductionTextKind.CargoConfirm => ("cargo-confirm", new string[] { "name" }),
            ProductionTextKind.CargoLoadConfirm => ("cargo-load-confirm", new string[] { }),
            ProductionTextKind.CargoAgain => ("cargo-again", new string[] { }),
            ProductionTextKind.CargoFood => ("cargo-food", new string[] { }),
            ProductionTextKind.CargoEmpty => ("cargo-empty", new string[] { "name" }),
            ProductionTextKind.CargoRow => ("cargo-row", new string[] { "city", "size", "text" }),
            ProductionTextKind.CargoRowNationality => ("cargo-row-nationality", new string[] { "city", "adjective", "size", "text" }),
            ProductionTextKind.CargoDemand => ("cargo-demand", new string[] { "name" }),
            ProductionTextKind.CargoSupply => ("cargo-supply", new string[] { "name" }),
            ProductionTextKind.CargoBack => ("cargo-back", new string[] { }),
            ProductionTextKind.ShipStructural => ("ship-structural", new string[] { }),
            ProductionTextKind.ShipPropulsion => ("ship-propulsion", new string[] { }),
            ProductionTextKind.ShipFuel => ("ship-fuel", new string[] { }),
            ProductionTextKind.ShipHabitation => ("ship-habitation", new string[] { }),
            ProductionTextKind.ShipLifeSupport => ("ship-life-support", new string[] { }),
            ProductionTextKind.ShipSolarEnergy => ("ship-solar-energy", new string[] { }),
            ProductionTextKind.ShipCount => ("ship-count", new string[] { "number" }),
            ProductionTextKind.ShipComponent => ("ship-component", new string[] { }),
            ProductionTextKind.ShipModule => ("ship-module", new string[] { }),
            ProductionTextKind.ShipFull => ("ship-full", new string[] { "text", "name" }),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        string id = "production." + suffix;
        if (!prepared.TryGetValue(kind, out var fragments))
        {
            fragments = new(NativeTextFragments.Catalog(pack), [id], parameters);
            prepared.Add(kind, fragments);
        }
        var message = fragments.Read(id, name => (name switch
        {
            "adjective" => values.Adjective,
            "city" => values.City,
            "name" => values.Name,
            "number" => values.Number,
            "percent" => values.Percent,
            "previous" => values.Previous,
            "price" => values.Price,
            "size" => values.Size,
            "stock" => values.Stock,
            "text" => values.Text,
            "treasury" => values.Treasury,
            "turns" => values.Turns,
            "unit" => values.Unit,
            _ => null
        }) ?? throw new InvalidDataException("Production parameter is unavailable: " + name));
        string text = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumCharacters)
        { NativeTextFragments.Catalog(pack).Error("production text must be nonblank and within the supported message bound"); }
        return text;
    }
}
