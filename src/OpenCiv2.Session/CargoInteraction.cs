using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Live C07 layout metadata. Keep authored labels independent of desktop controls.</summary>
public sealed record CargoDisplay(string Title, bool Paired)
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<InteractionSpec, CargoDisplay> displays = new();
    internal static InteractionSpec Bind(InteractionSpec spec, string title, bool paired = false)
    {
        displays.Add(spec, new(title, paired));
        return spec;
    }
    public static CargoDisplay? Read(InteractionSpec spec) => displays.TryGetValue(spec, out var value) ? value : null;
}

internal static class CargoInteraction
{
    internal static ResearchReply? Reply(CargoDecision pending, OperationInput input)
    {
        if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
        {
            // No default cargo is defined for dismissal. Confirmation/report dismissal returns to the menu.
            return new(pending is CargoMenu ? -1 : 1);
        }
        if (input.Kind != OperationInputKind.Choice || input.Choice is not { } choice)
        {
            return null;
        }

        if (pending is CargoConfirmation && choice == 2)
        {
            return new(0, 1);
        }

        return pending is CargoMenu && choice >= 4 ? new(choice - 4, 1) : new(choice);
    }

    internal static InteractionSpec Prompt(OperationContext context, CargoDecision pending, Func<int, ParticipantId> recipient)
    {
        if (pending is CargoMenu menu)
        {
            var options = new OwnedList<InteractionOption>(menu.Options.Select(o => new InteractionOption(o.Slot, ProductionText.Read(context, ProductionTextKind.CargoLoad, "Load " + o.Name, new(Name: o.Name))))
                .Concat(menu.Options.Select(o => new InteractionOption(o.Slot + 4, ProductionText.Read(context, ProductionTextKind.CargoReportLabel, "Report: " + o.Name, new(Name: o.Name))))));
            return CargoDisplay.Bind(new(ProductionText.Read(context, ProductionTextKind.CargoMenu, $"Choose cargo in {menu.CityName}.", new(City: menu.CityName)), recipient(menu.Owner), new CommandValue.City(menu.City), new(options.Select(o => o.Value)))
            { Options = options }, $"Cargo at {menu.CityName}", true);
        }
        if (pending is CargoConfirmation confirmation)
        {
            List<InteractionOption> actions = [
                new(0, ProductionText.Read(context, ProductionTextKind.CargoLoadConfirm, "Load cargo")),
                new(1, ProductionText.Read(context, ProductionTextKind.CargoAgain, "Choose again"))];
            if (!context.World.Globals.MessageOptions.ZoomToCity)
            { actions.Add(new(2, "Load cargo and zoom to city")); }
            return CargoDisplay.Bind(new(ProductionText.Read(context, ProductionTextKind.CargoConfirm, $"Load {confirmation.Name}?", new(Name: confirmation.Name)), recipient(confirmation.Owner), null, new(actions.Select(a => a.Value)))
            { Options = new(actions) }, "Confirm cargo");
        }
        if (pending is CargoReport report)
        {
            string text = report.Food ? ProductionText.Read(context, ProductionTextKind.CargoFood, "No commodity-city report is available for Food.")
                : report.Cities.Count == 0 ? ProductionText.Read(context, ProductionTextKind.CargoEmpty, $"No known cities supply or demand {report.Name}.", new(Name: report.Name))
                : string.Join("\n", report.Cities.Select(row =>
                {
                    string detail = ProductionText.Read(context, row.Demand ? ProductionTextKind.CargoDemand : ProductionTextKind.CargoSupply,
                        (row.Demand ? "Demands " : "Supplies ") + report.Name, new(Name: report.Name));
                    return ProductionText.Read(context, row.Adjective is null ? ProductionTextKind.CargoRow : ProductionTextKind.CargoRowNationality,
                        $"{row.Name} ({(row.Adjective is null ? "" : row.Adjective + ", ")}{row.Size}): " + detail,
                        new(City: row.Name, Adjective: row.Adjective, Size: ProductionText.Number(row.Size), Text: detail));
                }));
            if (context.ProductionText is not null)
            {
                text = ProductionText.Bound(text);
            }

            return CargoDisplay.Bind(new(text, recipient(report.Owner), null, new([0]))
            { Options = new([new(0, ProductionText.Read(context, ProductionTextKind.CargoBack, "Back to cargo"))]) }, $"Trade report · {report.Name}");
        }
        throw new InvalidOperationException("Unknown cargo decision");
    }
}
