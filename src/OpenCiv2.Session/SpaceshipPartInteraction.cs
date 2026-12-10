using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class SpaceshipPartInteraction
{
    private static readonly string[] Names = ["Structural", "Propulsion", "Fuel", "Habitation", "Life support", "Solar energy"];
    internal static InteractionSpec Prompt(OperationContext context, SpaceshipPartChoice choice, Func<int, ParticipantId> recipient)
    {
        ProductionTextKind[] kinds = [ProductionTextKind.ShipStructural, ProductionTextKind.ShipPropulsion, ProductionTextKind.ShipFuel,
            ProductionTextKind.ShipHabitation, ProductionTextKind.ShipLifeSupport, ProductionTextKind.ShipSolarEnergy];
        string Name(int part) => ProductionText.Read(context, kinds[part], Names[part]);
        int first = choice.Group == 1 ? 1 : 3;
        int[] counts = [choice.FirstCount, choice.SecondCount, choice.ThirdCount];
        int length = choice.Group == 1 ? 2 : 3;
        var options = new OwnedList<InteractionOption>(Enumerable.Range(0, length)
            .Select(i => new InteractionOption(i, Name(first + i), ProductionText.Read(context, ProductionTextKind.ShipCount, "Current count: " + counts[i], new(Number: ProductionText.Number(counts[i]))))));
        string prompt = choice.Group == 1 ? ProductionText.Read(context, ProductionTextKind.ShipComponent, "Choose a spaceship component.") : ProductionText.Read(context, ProductionTextKind.ShipModule, "Choose a spaceship module.");
        if (choice.FullPart is { } full)
        {
            string name = Name(full);
            prompt = ProductionText.Read(context, ProductionTextKind.ShipFull, prompt + "\n" + name + " is already full. Choose another part.", new(Text: prompt, Name: name));
        }
        // V07 has no cancellation sentinel. The player prompt admits only nominal subtype replies.
        return new(prompt, recipient(choice.Civilization), null, new(options.Select(o => o.Value)), Cancellable: false)
        { Options = options };
    }
}
