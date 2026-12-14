using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>Only the contacts and city facts disclosed by this issued P07 report.
/// A city here grants no authority to observe workers, units or production queues.</summary>
public sealed record ForeignDisplay(OwnedList<ForeignDisplay.Party> Parties, OwnedList<ForeignDisplay.Place>? Cities)
{
    public ForeignMinisterView View { get; private init; }
    public bool Veto { get; private init; }
    public sealed record Party(int Slot, string Ruler, string Nation, string Attitude, string Treaty, int? MilitaryCount = null);
    public sealed record Place(CityTarget City, string Name, bool Capital, string? Wonder);
    private static readonly ConditionalWeakTable<InteractionSpec, ForeignDisplay> displays = new();
    public static ForeignDisplay? Read(InteractionSpec? spec) => spec is not null && displays.TryGetValue(spec, out var display) ? display : null;
    // V05/V06 route an already prepared visit to its private participant.
    internal static InteractionSpec ForRecipient(InteractionSpec visit, ParticipantId recipient)
    {
        if (visit.Recipient == recipient)
        {
            return visit;
        }

        var result = visit with { Recipient = recipient };
        if (Read(visit) is { } display)
        {
            displays.Add(result, display);
        }

        return result;
    }
    internal static void Pending(InteractionSpec? prompt, ForeignMinisterOperationState report)
    {
        if (report.Meeting is { } meeting)
        {
            if (meeting.Denied is not null)
            {
                Notice(prompt, ForeignMinisterView.Intelligence, true);
            }

            return;
        }
        if (report.View == ForeignMinisterView.Contacts)
        {
            Attach(prompt, report.Foreign, null);
        }
        else if (report.View == ForeignMinisterView.Intelligence && report.Embassy is not null)
        {
            Attach(prompt, null, report.Embassy);
        }
        else
        {
            Notice(prompt, report.View);
        }
    }
    internal static void Notice(InteractionSpec? prompt, ForeignMinisterView view, bool veto = false)
    {
        if (prompt is not null)
        {
            displays.GetValue(prompt, _ => new(OwnedList<Party>.Empty, null) { View = view, Veto = veto });
        }
    }
    internal static void Attach(InteractionSpec? prompt, ForeignMinisterReport? report, EmbassyReport? embassy)
    {
        if (prompt is null || report is null && embassy is null)
        {
            return;
        }

        displays.GetValue(prompt, _ => embassy is null
            ? new(new(report!.Contacts.Select(row => Identity(row.Contact, row.MilitaryCount))), null)
            : new(new([Identity(embassy.Contact, embassy.MilitaryCount)]), new(embassy.Cities.Select(city => new Place(city.City, city.Name, city.Capital, city.WonderProduction)))) { View = ForeignMinisterView.Intelligence });
        static Party Identity(DiplomaticReportContact contact, int? military) => new(contact.Civilization, $"{contact.Title} {contact.Leader}", contact.Name, contact.Attitude, contact.Treaty.ToString(), military);
    }
}
