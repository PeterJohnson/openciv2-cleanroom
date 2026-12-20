using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Read-only presentation for an issued C06 question. Help is restricted
/// to the actual options and never asks the live chooser to recalculate.</summary>
public sealed class ProductionDisplay(string title, int? current, OwnedList<string> restrictions)
{
    // Free item replies are paired with the ordinary signed product id.
    public const int FreeOffset = 256;
    public static string Shields(int count) => count == 1 ? "1 shield" : $"{count} shields";
    public static string Turns(int count) => count == 1 ? "1 turn" : $"{count} turns";

    // Keep the presentation estimate with this snapshot, outside the native
    // save format. Standalone rows can still estimate from their stored output.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CityStatusRow, string> estimates = new();
    internal static void AttachTurns(CityStatusRow city, int support) =>
        estimates.Add(city, Turns(ProductionOrders.EstimateBuildTurns(city.ShieldCost, city.ShieldStock, city.Shields - support)));
    public static string Turns(CityStatusRow city) => estimates.TryGetValue(city, out var estimate)
        ? estimate : Turns(ProductionOrders.EstimateBuildTurns(city.ShieldCost, city.ShieldStock, city.Shields));

    public static bool FreeChoice(int value) => value >= FreeOffset - RuleLimits.Improvements;
    public string Title { get; } = title;
    public int? Current { get; } = current;
    public OwnedList<string> Restrictions { get; } = restrictions;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<InteractionSpec, ProductionDisplay> displays = new();
    private readonly Dictionary<int, string> references = new();
    internal void Capture(InteractionSpec spec, RuleTables rules)
    {
        foreach (var option in spec.Options)
        {
            int item = option.Value;
            if (FreeChoice(item))
            { continue; }
            string facts;
            AdvanceReference requirement;
            if (item >= 0)
            {
                var unit = rules.Units[item];
                requirement = unit.Prerequisite;
                facts = $"{unit.Domain} · Attack {unit.Attack} · Defense {unit.Defense} · Firepower {unit.Firepower}";
            }
            else
            {
                var building = rules.Improvements[-item];
                requirement = building.Prerequisite;
                facts = item == -BuildingIds.Capitalization ? "Converts shields to gold instead of completing an item." :
                    item < -BuildingIds.Capitalization ? "A wonder can be completed only once." :
                    $"Upkeep {building.Upkeep} gold";
            }
            if ((int)requirement >= 0 && (int)requirement < rules.Advances.Length)
            { facts += "\nRequires " + RuleText.Display(rules.Advances[(int)requirement].Identity.Name); }
            references.Add(item, option.Label + "\n" + option.Detail + "\n" + facts);
        }
        Attach(spec);
    }
    internal void Attach(InteractionSpec spec) => displays.Add(spec, this);
    public static ProductionDisplay? Read(InteractionSpec? spec) =>
        spec is not null && displays.TryGetValue(spec, out var display) ? display : null;
    public static EncyclopediaSubject Subject(int item) => item >= 0 ? new(EncyclopediaSubjectKind.Unit, item) : new(EncyclopediaSubjectKind.Improvement, -item);
    public static string? Reference(InteractionSpec? spec, EncyclopediaSubject subject)
    {
        if (Read(spec) is not { Current: not null } display)
        {
            return null;
        }

        int item = subject.Kind == EncyclopediaSubjectKind.Unit ? subject.Slot : -subject.Slot;
        return Subject(item) == subject ? display.references.GetValueOrDefault(item) : null;
    }
}

/// <summary>The A02 alternatives that went with this local result. Reviewing them
/// must never advance either random stream or issue another production command.</summary>
public sealed record ProductionAdviceDisplay(CityTarget City, OwnedList<ProductionAdviceDisplay.Recommendation> Options)
{
    public sealed record Recommendation(int Item, string Name, bool Military, bool Preferred, string Explanation);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<OwnedList<NamedValue>, ProductionAdviceDisplay> entries = new();
    public static ProductionAdviceDisplay? Read(OwnedList<NamedValue>? result) =>
        result is not null && entries.TryGetValue(result, out var entry) ? entry : null;
    internal void Attach(OwnedList<NamedValue> result) => entries.Add(result, this);
}

public enum PlayerProductionAction { Choose, Set, Buy, Sell, Advice, Automate }

/// <summary>C06 player transactions over the shared actual economy/production/A02 graph.
/// The caller admits the city and input phase. Selection owns one opening stock snapshot;
/// retained confirmation uses the actual PlayerProduction transaction and semantic target.</summary>
public sealed class PlayerProductionOperation(SinglePlayerGameplay gameplay, CityTarget city,
    PlayerProductionAction action, int operand, Func<int, ParticipantId> recipient, SinglePlayerCityTurns? cities = null,
    Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) : IContinuation, IPlayerProductionEffects
{
    private PlayerProduction? service;
    private PlayerProduction.Purchase? purchase;
    private PlayerProduction.Sale? sale;
    private PlayerProduction.Change? change;
    private IReadOnlyList<ProductionOption>? options;
    private readonly List<UnavailableProductionOption> unavailable = [];
    private InteractionSpec? decision;
    private OperationStep? completed;
    private OperationContext? current;
    private bool started, choosing, faulted, disposed;
    private bool freeNotice;
    private SpaceshipConstruction.Operation? part;
    private Core.Units.UnitCreation.Operation? creating;
    private InteractionSpec? contact;
    private string? granted;
    private bool FreeEnabled => intelligence is not null && cities is not null && World.Globals.Multiplayer == GameMode.SinglePlayer && World.Globals.GameOptions.CheatMode;
    private OperationContext Current => current ?? throw new InvalidOperationException("No active player production operation");
    private GameState World => Current.World;
    private bool Live => World.Entities.Cities.Live(city.Slot) && World.Entities.Cities.At(city.Slot).Token == city.Token;
    private OwnedList<NamedValue> CityValue => new([new("city", new CommandValue.City(city))]);

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        { throw new InvalidOperationException("Failed player production cannot resume"); }
        if (completed is not null)
        { return completed; }
        current = context;
        try
        {
            if (creating is not null && !creating.Completed)
            { return CreateUnit(input); }
            if (freeNotice)
            { return Finish(true); }
            if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
            {
                purchase?.Complete(false);
                sale?.Complete(false);
                change?.Complete(false);
                return Finish(false);
            }
            if (!started)
            {
                started = true;
                if (!Live)
                { return Fail("city_not_available"); }
                service = new(World, context.Process.Rules.Definitions, gameplay.Economy, gameplay.Production, this);
                if (action == PlayerProductionAction.Buy)
                { return BeginPurchase(); }
                if (action == PlayerProductionAction.Sell)
                { return BeginSale(); }
                if (action == PlayerProductionAction.Advice)
                {
                    var recommendation = Advice();
                    context.Publish();
                    return completed = new(Result: recommendation);
                }
                gameplay.Economy.Calculate(city.Slot, false);
                gameplay.Production.SaveBuildState(city.Slot);
                var instant = World.Globals.GameOptions.Advice ? ProductionAdviceDisplay.Read(Advice()) : null;
                if (action == PlayerProductionAction.Automate)
                {
                    ref var record = ref World.Entities.Cities.At(city.Slot);
                    record.Flags.Autobuild = true;
                    record.Flags.UnitsOnlyAutomation = operand == 1;
                    record.Flags.ImprovementsOnlyAutomation = operand == 2;
                    gameplay.Production.Set(city.Slot, 99);
                    context.Effect("city.production.automated", CityValue);
                    return Finish(true);
                }
                options = gameplay.Production.Options(city.Slot, unavailable);
                if (action == PlayerProductionAction.Set)
                { return BeginChange(operand); }
                if (options.Count == 0)
                { return Fail("production_not_available"); }
                choosing = true;
                decision = new(ProductionText.Read(Current, ProductionTextKind.Choose, "Choose production for " + World.Entities.Cities.At(city.Slot).Name, new(City: World.Entities.Cities.At(city.Slot).Name)),
                    recipient(World.Entities.Cities.At(city.Slot).Owner.Value), new CommandValue.City(city), new(options.Select(o => o.Item)))
                {
                    Options = new(options.Select(o =>
                    {
                        var rules = Current.Process.Rules.Definitions;
                        int rows = o.Item >= 0 ? unchecked((sbyte)rules.Units[o.Item].CostRows) : rules.Improvements[-o.Item].CostRows;
                        int cost = unchecked(rows * World.Calculation.ShieldRows);
                        string category = o.Item switch
                        {
                            >= 0 => "Unit",
                            -BuildingIds.Capitalization => "Capitalization",
                            < -BuildingIds.Capitalization => "Wonder",
                            <= -BuildingIds.Structural => "Spaceship",
                            _ => "Improvement"
                        };
                        string text = ProductionText.Read(Current, o.ExpiredWonder ? ProductionTextKind.OptionExpired : ProductionTextKind.Option,
                            $"{ProductionDisplay.Turns(o.Turns)} · {ProductionDisplay.Shields(o.Stock)}" + (o.ExpiredWonder ? " · Expired wonder" : ""),
                            new(Turns: ProductionText.Number(o.Turns), Stock: ProductionText.Number(o.Stock)));
                        if (o.Item == -BuildingIds.Capitalization)
                        { text = "Convert production to gold"; }
                        int loss = World.Production.SavedStock - o.Stock;
                        string detail = $"{text} · {category}";
                        if (instant?.Options.FirstOrDefault(candidate => candidate.Item == o.Item) is { } advice)
                        {
                            detail += advice.Military ? " · Military advice" : " · Domestic advice";
                        }
                        if (o.Item != -BuildingIds.Capitalization)
                        {
                            detail += $" · Cost {cost}";
                        }

                        if (loss > 0)
                        {
                            detail += $" · Lose {ProductionDisplay.Shields(loss)}";
                        }

                        return new InteractionOption(o.Item, o.Name, detail)
                        {
                            Illustration = o.Item >= 0 ? new(RuleIllustrationKind.Unit, o.Item) : new(RuleIllustrationKind.Building, -o.Item)
                        };
                    }))
                };
                if (FreeEnabled)
                {
                    var free = decision.Options.Select(o => new InteractionOption(o.Value + ProductionDisplay.FreeOffset,
                        "Free item", o.Label)).ToArray();
                    decision = decision with
                    {
                        Choices = new(decision.Choices.Concat(free.Select(o => o.Value))),
                        Options = new(decision.Options.Concat(free))
                    };
                }
                int currentItem = World.Entities.Cities.At(city.Slot).Production;
                var definitions = context.Process.Rules.Definitions;
                string currentName = RuleText.Display(currentItem >= 0 ? definitions.Units[currentItem].Identity.Name :
                    definitions.Improvements[-currentItem].Identity.Name);
                var blocked = unavailable.Select(o => RuleText.Display(o.Name) + " · " +
                    RuleRejectionPresentation.Describe(o.Rejection, definitions, context.UnitActionText)).ToArray();
                new ProductionDisplay($"{World.Entities.Cities.At(city.Slot).Name} · {currentName} · {ProductionDisplay.Shields(World.Production.SavedStock)}", currentItem, new(blocked)).Capture(decision, definitions);
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: decision);
            }
            if (input.Kind != OperationInputKind.Choice)
            { return new(CommandStatus.AwaitingInteraction, Interaction: decision); }
            if (part is not null)
            { return Assemble(input.Choice); }
            if (choosing)
            {
                choosing = false;
                if (!Live)
                { return Fail("city_not_available"); }
                int choice = input.Choice ?? throw new InvalidOperationException("Missing production choice");
                return ProductionDisplay.FreeChoice(choice) ? FreeItem(choice - ProductionDisplay.FreeOffset) : BeginChange(choice);
            }
            bool accepted = input.Choice == 1;
            return Finish(change is not null ? change.Complete(accepted)
                : sale is not null ? sale.Complete(accepted) : purchase!.Complete(accepted));
        }
        catch { faulted = true; context.Publish(); throw; }
        finally { current = null; }
    }
    private OwnedList<NamedValue> Advice()
    {
        var unit = new ProductionRecommendation();
        var building = new ProductionRecommendation();
        int choice = gameplay.ProductionChoice.Choose(city.Slot,
            FormattableString.Invariant($"production/{Current.Correlation.Session.Value}/{Current.Correlation.Command.Value}/advice"), unit, building);
        var result = new OwnedList<NamedValue>([.. CityValue,
            new("choice", new CommandValue.Integer(choice)), new("unit", new CommandValue.Integer(unit.Value)),
            new("building", new CommandValue.Integer(building.Value))]);
        Current.Effect("city.production.advice", result);
        var recommendations = new List<ProductionAdviceDisplay.Recommendation>();
        if (unit.Value != 999 || building.Value != 999)
        {
            var text = gameplay.ProductionAdviceText();
            Present(unit.Value, true);
            Present(building.Value, false);
            void Present(int item, bool military)
            {
                if (item == 999)
                {
                    return;
                }

                var rules = Current.Process.Rules.Definitions;
                string name = item >= 0 ? RuleText.Display(rules.Units[item].Identity.Name)
                    : RuleText.Display(rules.Improvements[-item].Identity.Name);
                var message = text?.Read(military, name, item < -BuildingIds.Capitalization);
                string fallback = item >= 0 ? $"Attack {rules.Units[item].Attack} · Defense {rules.Units[item].Defense} · Firepower {rules.Units[item].Firepower}"
                    : item < -BuildingIds.Capitalization ? "Only one city can finish this wonder."
                    : item == -BuildingIds.Capitalization ? "Convert shields into gold."
                    : $"Upkeep {rules.Improvements[-item].Upkeep} gold.";
                recommendations.Add(new(item, name, military, item == choice, message?.Body ?? fallback));
                if (message is not null)
                {
                    Current.Notify?.Invoke(World.Entities.Cities.At(city.Slot).Owner,
                        message.Title is { Length: > 0 } title ? title + "\n" + message.Body : message.Body);
                }
            }
        }
        new ProductionAdviceDisplay(city, new(recommendations)).Attach(result);
        return result;
    }
    private OperationStep BeginChange(int item)
    {
        if (!options!.Any(o => o.Item == item))
        {
            Current.Publish();
            var rejected = unavailable.FirstOrDefault(option => option.Id == item);
            return completed = new(CommandStatus.Failed,
                rejected is null ? null : RuleRejectionPresentation.Values(rejected.Rejection, Current.Process.Rules.Definitions, Current.UnitActionText),
                "production_not_available");
        }
        change = service!.BeginChange(city.Slot, item);
        if (change is null)
        { return Fail("production_not_available"); }
        var quote = change.Quote;
        if (!quote.ConfirmationRequired)
        { return Finish(change.Complete(true)); }
        return Ask(ProductionText.Read(Current, ProductionTextKind.Change, $"Change {quote.PreviousName} to {quote.Name}? The {quote.PenaltyPercent}% category penalty leaves {ProductionDisplay.Shields(quote.Stock)}.", new(Previous: quote.PreviousName, Name: quote.Name, Percent: ProductionText.Number(quote.PenaltyPercent), Stock: ProductionText.Number(quote.Stock))),
            quote.Owner, ProductionText.Read(Current, ProductionTextKind.ChangeProduction, "Change production"));
    }
    private OperationStep BeginPurchase()
    {
        purchase = service!.BeginPurchase(city.Slot);
        if (purchase is null)
        { return Fail("purchase_not_available"); }
        var quote = purchase.Quote;
        string prompt = quote.Availability switch
        {
            ProductionPurchaseAvailability.Disorder => ProductionText.Read(Current, ProductionTextKind.PurchaseDisorder, "Units cannot be purchased while this city is in disorder."),
            ProductionPurchaseAvailability.InsufficientFunds => ProductionText.Read(Current, ProductionTextKind.PurchaseInsufficient, $"Buying {quote.Name} costs {quote.Price} gold; treasury has {quote.Treasury}.", new(Name: quote.Name, Price: ProductionText.Number(quote.Price), Treasury: ProductionText.Number(quote.Treasury))),
            _ => ProductionText.Read(Current, ProductionTextKind.Purchase, $"Buy shields for {quote.Name} for {quote.Price} gold? Treasury: {quote.Treasury}. Production completes during the city turn.", new(Name: quote.Name, Price: ProductionText.Number(quote.Price), Treasury: ProductionText.Number(quote.Treasury)))
        };
        if (quote.Availability == ProductionPurchaseAvailability.Disorder)
        { prompt += $"\n{quote.Name} · {quote.Price} gold · Treasury {quote.Treasury}"; }
        return Ask(prompt, quote.Owner, quote.Availability == ProductionPurchaseAvailability.Available ? ProductionText.Read(Current, ProductionTextKind.Buy, "Buy shields") : "", quote.Availability == ProductionPurchaseAvailability.Available);
    }
    private OperationStep BeginSale()
    {
        sale = service!.BeginSale(city.Slot, operand);
        if (sale is null)
        { return Fail("sale_not_available"); }
        int owner = World.Entities.Cities.At(city.Slot).Owner.Value;
        string prompt = ProductionText.Read(Current, ProductionTextKind.Sell, $"Sell {sale.Quote.Name} for {sale.Quote.Price} gold?", new(Name: sale.Quote.Name, Price: ProductionText.Number(sale.Quote.Price)));
        prompt += $"\nTreasury {World.Civilizations[owner].Gold} gold. The city loses this improvement.";
        if (!PlayerProduction.UnrestrictedSales(World))
        { prompt += " No more sales here this turn."; }
        return Ask(prompt, owner, ProductionText.Read(Current, ProductionTextKind.SellImprovement, "Sell improvement"));
    }
    private OperationStep Ask(string text, int owner, string accept, bool permitted = true)
    {
        decision = new(text, recipient(owner), new CommandValue.City(city), new(permitted ? [0, 1] : [0]))
        { Options = new(permitted ? [new(0, ProductionText.Read(Current, ProductionTextKind.Cancel, "Cancel")), new(1, accept)] : new InteractionOption[] { new(0, ProductionText.Read(Current, ProductionTextKind.Close, "Close")) }) };
        var heading = action switch
        {
            PlayerProductionAction.Buy => "Buy production",
            PlayerProductionAction.Sell => "Sell improvement",
            _ => "Change production"
        };
        new ProductionDisplay(heading + " · " + World.Entities.Cities.At(city.Slot).Name, null, OwnedList<string>.Empty).Attach(decision);
        Current.Publish();
        return new(CommandStatus.AwaitingInteraction, Interaction: decision);
    }
    private OperationStep FreeItem(int item)
    {
        if (!FreeEnabled || options!.FirstOrDefault(o => o.Item == item) is not { } selected)
        { return Fail("production_not_available"); }
        ref var target = ref World.Entities.Cities.At(city.Slot);
        granted = selected.Name;
        if (item >= 0)
        {
            creating = gameplay.Lifecycle.Units.Begin(new((byte)item), target.Owner, target.Position, $"production/free/{Current.Correlation.Command.Value}");
            return CreateUnit(new(OperationInputKind.Begin));
        }
        else if (-item < BuildingIds.Structural)
        { BuildingQueries.SetBuilding(World, city.Slot, -item, true); }
        else if (-item < BuildingIds.Capitalization)
        {
            part = cities!.Spaceship.BeginAddPart(target.Owner.Value, -item - BuildingIds.Structural);
            return Assemble(null);
        }
        else if (-item > BuildingIds.Capitalization)
        { World.Globals.WonderCity[-item - BuildingIds.Capitalization - 1] = (short)city.Slot.Value; }
        else
        { return Finish(false); }
        return FreeResult();
    }

    private OperationStep CreateUnit(OperationInput input)
    {
        var previous = creating!.Pending;
        var pending = creating.Resume(DiplomaticContactInteraction.Reply(previous, input));
        if (!ReferenceEquals(previous, pending))
        { contact = null; }
        Current.Publish();
        if (pending is not null)
        {
            contact ??= DiplomaticContactInteraction.Prompt(Current, pending, recipient, intelligence!, ref contact);
            return new(CommandStatus.AwaitingInteraction, Interaction: contact);
        }
        if (!creating.Completed)
        { return new(CommandStatus.Pending) { ReadyToContinue = true }; }
        if (creating.Created is null)
        { return Fail("unit_capacity"); }
        if (!Live)
        { return Fail("city_not_available"); }
        return FreeResult();
    }

    private OperationStep Assemble(int? reply)
    {
        if (part!.Resume(reply) is { } question)
        {
            decision = SpaceshipPartInteraction.Prompt(Current, question, recipient, i => cities!.SpaceValues.Parts[i].MaximumCount);
            Current.Publish();
            return new(CommandStatus.AwaitingInteraction, Interaction: decision);
        }
        return part.Result >= 0 ? FreeResult() : Fail("production_not_available");
    }

    private OperationStep FreeResult()
    {
        gameplay.Economy.Calculate(city.Slot);
        Current.Effect("city.free_item", CityValue);
        Current.Publish();
        freeNotice = true;
        var target = World.Entities.Cities.At(city.Slot);
        decision = new($"{target.Name} received {granted} without spending shields.", recipient(target.Owner.Value),
            new CommandValue.City(city), new([1]), Cancellable: false)
        { Options = new([new(1, "Continue", "")]) };
        return new(CommandStatus.AwaitingInteraction, Interaction: decision);
    }

    private OperationStep Finish(bool accepted)
    { Current.Publish(); return completed = new(accepted ? CommandStatus.Completed : CommandStatus.Cancelled, CityValue, accepted ? "" : "cancelled"); }
    private OperationStep Fail(string code)
    { Current.Publish(); return completed = new(CommandStatus.Failed, Code: code); }
    public void Sound(ProductionTransactionSound sound) => Current.Effect("city.transaction_sound",
        new([new("sound", new CommandValue.Text(sound.ToString()))]));
    public void SaleDenied(CityTarget target, ProductionSaleDenial reason) => Current.Effect("city.sale_denied",
        new([new("city", new CommandValue.City(target)), new("reason", new CommandValue.Text(reason.ToString()))]));
    public void Purchased(ProductionPurchaseQuote quote) => Current.Effect("city.production_bought",
        new([new("city", new CommandValue.City(quote.City)), new("price", new CommandValue.Integer(quote.Price))]));
    public void Sold(ProductionSaleQuote quote) => Current.Effect("city.improvement_sold",
        new([new("city", new CommandValue.City(quote.City)), new("improvement", new CommandValue.Integer(quote.Improvement)),
            new("price", new CommandValue.Integer(quote.Price))]));
    public void Changed(ProductionChangeQuote quote, bool accepted) => Current.Effect(accepted ? "city.production" : "city.production_rejected", CityValue);
    public void Dispose() { creating?.Dispose(); part?.Dispose(); disposed = true; }
}
