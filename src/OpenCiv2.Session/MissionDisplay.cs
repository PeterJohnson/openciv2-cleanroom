using System.Runtime.CompilerServices;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Session;

/// <summary>V06 display data for the authorized actor, scoped to the issued decision.</summary>
public sealed record MissionDisplay(string Heading, string Location, string Context, int? Agent = null, bool SeparateCancel = false, int? Price = null)
{
    private static readonly ConditionalWeakTable<InteractionSpec, MissionDisplay> displays = new();
    public static MissionDisplay? Read(InteractionSpec? question) => question is not null && displays.TryGetValue(question, out var value) ? value : null;
    internal static InteractionSpec Bind(InteractionSpec question, MissionDisplay display)
    {
        displays.Add(question, display);
        return question;
    }
    internal static void Revolt(InteractionSpec question, OperationContext context, RevoltOffer offer)
    {
        ref var target = ref context.World.Civilizations[offer.Victim];
        string government = RuleText.Display(context.Process.Rules.Definitions.Governments[(byte)target.Government].Identity.Name);
        Bind(question, new("Incite revolt", offer.CityName, $"{government}   ·   Treasury: {context.World.Civilizations[offer.Actor].Gold} gold", Price: offer.Price));
    }
}
