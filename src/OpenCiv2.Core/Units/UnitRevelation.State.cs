using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core.Units;

public enum UnitRevelationPhase { Initial, CityContact, UnitContact, Completed }
public sealed record RevelationEntry(MapPoint Origin, int Owner, RuleDomain Domain, bool Extended, bool Hidden,
    bool OriginOcean, bool FullMap, bool OriginPublished);
public sealed record RevelationNeighbor(int Direction, MapPoint Position, int? Unit, int? Owner, int? Type);
public sealed record UnitRevelationState(int Slot, bool AllowContact, string Call, bool RetainedContact, UnitRevelationPhase Phase,
    RevelationEntry? Entry, RevelationNeighbor? Neighbor, DiplomaticContactState? Contact, OwnedList<string> PresentationFailures);

public sealed partial class UnitRevelation
{
    public Operation Restore(UnitRevelationState saved)
    {
        ValidateState(saved);
        if (saved.RetainedContact != (contact is not null))
        { throw new ArgumentException("Revelation contact services changed"); }
        return new(this, saved.Slot, saved.AllowContact, saved.Call, saved);
    }
    public static void ValidateState(UnitRevelationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool waiting = saved.Phase is UnitRevelationPhase.CityContact or UnitRevelationPhase.UnitContact;
        if (saved.Slot is < 0 or >= EntityLimits.Units || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || waiting != (saved.Entry is not null) || waiting != (saved.Neighbor is not null) || waiting != (saved.Contact is not null)
            || waiting && (!saved.AllowContact || !saved.RetainedContact)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == UnitRevelationPhase.Initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid unit revelation checkpoint"); }
        if (saved.Entry is { } entry && saved.Neighbor is { } neighbor)
        {
            bool unit = saved.Phase == UnitRevelationPhase.UnitContact;
            if (entry.Owner is < 0 or >= EntityLimits.Civilizations || neighbor.Direction is < 0 or >= MapLimits.Directions
                || unit != neighbor.Unit.HasValue || unit != neighbor.Owner.HasValue || unit != neighbor.Type.HasValue
                || neighbor.Unit is < 0 or >= EntityLimits.Units || neighbor.Owner is < 0 or >= EntityLimits.Civilizations
                || neighbor.Type is < 0 or >= RuleLimits.UnitTypes || unit && neighbor.Owner == entry.Owner
                || saved.Phase == UnitRevelationPhase.CityContact && !entry.OriginPublished)
            { throw new ArgumentException("Invalid retained revelation scan"); }
            var contact = saved.Contact!;
            DiplomaticContact.ValidateState(contact);
            if (contact.First != entry.Owner || contact.Second == entry.Owner || unit && contact.Second != neighbor.Owner
                || contact.Focus != neighbor.Position || contact.Call != saved.Call + "/adjacent-" + neighbor.Direction
                || contact.Phase is DiplomaticContactPhase.Initial or DiplomaticContactPhase.Completed)
            { throw new ArgumentException("Invalid revelation contact child"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && slot is >= 0 and < EntityLimits.Units
            && (stage is Stage.Start or Stage.Complete || stage is Stage.CityContact or Stage.UnitContact && child is { CanCapture: true });
        public UnitRevelationState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Revelation has no checkpoint boundary"); }
            bool waiting = stage is Stage.CityContact or Stage.UnitContact, unit = stage == Stage.UnitContact;
            var saved = new UnitRevelationState(slot, allowContact, call, parent.contact is not null, stage switch
            {
                Stage.Start => UnitRevelationPhase.Initial,
                Stage.CityContact => UnitRevelationPhase.CityContact,
                Stage.UnitContact => UnitRevelationPhase.UnitContact,
                _ => UnitRevelationPhase.Completed
            }, waiting ? new(origin, owner, domain, extended, hidden, originOcean, fullMap, originPublished) : null,
                waiting ? new(next, point, unit ? other : null, unit ? otherOwner : null, unit ? otherType : null) : null,
                child?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(UnitRevelationState saved)
        {
            stage = saved.Phase switch
            {
                UnitRevelationPhase.Initial => Stage.Start,
                UnitRevelationPhase.CityContact => Stage.CityContact,
                UnitRevelationPhase.UnitContact => Stage.UnitContact,
                _ => Stage.Complete
            };
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Entry is { } entry && saved.Neighbor is { } neighbor)
            {
                origin = entry.Origin;
                owner = entry.Owner;
                domain = entry.Domain;
                extended = entry.Extended;
                hidden = entry.Hidden;
                originOcean = entry.OriginOcean;
                fullMap = entry.FullMap;
                originPublished = entry.OriginPublished;
                next = neighbor.Direction;
                point = neighbor.Position;
                other = neighbor.Unit ?? 0;
                otherOwner = neighbor.Owner ?? 0;
                otherType = neighbor.Type ?? 0;
                child = parent.contact!.Restore(saved.Contact!);
                Pending = child.Pending;
            }
        }
    }
}
