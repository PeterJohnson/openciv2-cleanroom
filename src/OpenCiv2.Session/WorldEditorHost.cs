using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal WorldEditorStatus EditorStatus
    {
        get
        {
            state.RequireActive();
            var world = state.World;
            bool settled = !state.ContentEditing && !state.Advancing && !state.Pending && state.Requests.Count == 0 && state.Replies.Count == 0
                && world.Globals.Multiplayer == GameMode.SinglePlayer && state.SinglePlayer is { Initialized: true, Stopped: false };
            bool available = settled && state.SinglePlayer!.NeedsInput;
            int passwords = Enumerable.Range(0, EntityLimits.Civilizations).Count(c => world.Multiplayer.Passwords.Present[c]);
            return new(available, world.Globals.GameOptions.CheatMode, world.Globals.Status.Cheated, passwords, world.Globals.Status.Scenario)
            { ControlAvailable = available || settled && state.SinglePlayer!.AtRoundBoundary };
        }
    }

    internal WorldEditorTile? InspectEditor(MapPoint position)
    {
        var status = EditorStatus;
        if (!status.Available || !status.Enabled || !state.World.Map.Geometry.InBounds(position))
        {
            return null;
        }
        var world = state.World;
        var rules = state.Process.Rules.Definitions;
        List<EditorUnit> units = [];
        List<EditorCity> cities = [];
        List<EditorCityOption> options = [];
        for (int i = 0; i < world.Entities.Units.End; ++i)
        {
            ref readonly var unit = ref world.Entities.Units.Storage[i];
            if (!unit.Token.Occupied || unit.Position != position)
            {
                continue;
            }
            var type = unit.Type.Value < rules.Units.Length ? rules.Units[unit.Type.Value] : null;
            units.Add(new(new(new((ushort)i), unit.Token), unit.Owner,
                type is null ? "Unknown unit" : RuleText.Display(type.Identity.Name), unit.Flags.Veteran,
                unit.MovesUsed, unit.Damage, type?.HitPoints ?? 0, unit.Home, type?.Domain == RuleDomain.Land,
                unit.Orders == UnitOrder.Fortified, type?.Role == RuleRole.Trade, unit.Counter,
                CivilizationText.Adjective(world, state.Process.Rules, unit.Owner.Value)));
        }
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            ref readonly var city = ref world.Entities.Cities.Storage[i];
            if (!city.Token.Occupied)
            {
                continue;
            }
            var target = new CityTarget(new((ushort)i), city.Token);
            string civilization = CivilizationText.Adjective(world, state.Process.Rules, city.Owner.Value);
            options.Add(new(target, city.Owner, city.Name, civilization));
            if (city.Position == position)
            {
                var improvements = city.Improvements;
                cities.Add(new(target, city.Owner, city.Name, city.Size, city.ShieldBox, city.Flags.Objective, civilization)
                {
                    Improvements = new(Enumerable.Range(BuildingIds.Palace, BuildingIds.Last)
                        .Where(improvements.Contains).Select(id => RuleText.Display(rules.Improvements[id].Identity.Name)))
                });
            }
        }
        return new(new(units), new(cities), new(options), new(rules.Commodities.Select(c => RuleText.Display(c.Name))));
    }

    internal InputReceipt ApplyEditor(WorldEdit edit)
    {
        var status = EditorStatus;
        if (!status.Available && !(edit.Kind == WorldEditKind.ToggleMode && status.ControlAvailable))
        {
            return new(false, "editor_busy");
        }
        if (!Enum.IsDefined(edit.Kind) || edit.Owner is { Value: >= EntityLimits.Civilizations })
        {
            return new(false, "invalid_edit");
        }
        if (state.Revision == ulong.MaxValue)
        {
            return new(false, "revision_exhausted");
        }
        var world = state.World;
        if (edit.Kind == WorldEditKind.ToggleMode)
        {
            if (edit.Unit is not null || edit.City is not null || edit.Source is not null || edit.Owner is not null || edit.Value is < 0 or > 1)
            {
                return new(false, "invalid_edit");
            }
            if (status.PasswordCount != 0)
            {
                return new(false, "editor_passwords");
            }
            if (!status.Enabled && !status.EverCheated)
            {
                if (edit.Value == 0)
                {
                    return new(false, "editor_confirmation_required");
                }
                world.Globals.Status.Cheated = true;
            }
            world.Globals.GameOptions.CheatMode = !status.Enabled;
            state.Publish();
            return new(true, "");
        }
        if (!status.Enabled)
        {
            return new(false, "editor_disabled");
        }
        if (edit.Kind == WorldEditKind.ThroneUpgrade)
        {
            if (edit.Owner is not { } actor || actor.Value != world.Multiplayer.LocalHuman
                || edit.Unit is not null || edit.City is not null || edit.Source is not null
                || ThroneInteraction.Selection(edit.Value) is not { } selected)
            { return new(false, "invalid_edit"); }
            using var upgrade = ThroneProgress.BeginUpgrade(world, actor.Value);
            if (upgrade?.Select(selected) != true)
            { return new(false, "edit_unavailable"); }
            state.Publish();
            return new(true, "");
        }
        bool unitEdit = edit.Kind is >= WorldEditKind.UnitVeteran and <= WorldEditKind.UnitCargo;
        bool numeric = edit.Kind is WorldEditKind.UnitDamage or WorldEditKind.UnitCargo or WorldEditKind.CitySize or WorldEditKind.CityShields;
        bool source = edit.Kind is WorldEditKind.UnitHome or WorldEditKind.CityCopyImprovements;
        if (edit.Owner is null || (!numeric && edit.Value != 0) || (!source && edit.Source is not null)
            || (unitEdit ? edit.Unit is null || edit.City is not null : edit.City is null || edit.Unit is not null)
            || edit.Kind == WorldEditKind.CityCopyImprovements && edit.Source is null)
        {
            return new(false, "invalid_edit");
        }
        var mutations = new WorldObjectEditor(world, state.Process.Rules.Definitions);
        ObjectEditResult result;
        if (unitEdit)
        {
            var selected = mutations.Select(edit.Unit!.Value);
            if (selected is null || selected.Owner != edit.Owner)
            {
                return new(false, "stale_target");
            }
            UnitEdit accepted = edit.Kind switch
            {
                WorldEditKind.UnitVeteran => new UnitEdit.Veteran(),
                WorldEditKind.UnitMovement => new UnitEdit.Movement(),
                WorldEditKind.UnitDamage => new UnitEdit.Damage(edit.Value),
                WorldEditKind.UnitHome => new UnitEdit.Home(edit.Source),
                WorldEditKind.UnitFortification => new UnitEdit.Fortification(),
                WorldEditKind.UnitCargo => new UnitEdit.Cargo(edit.Value),
                _ => throw new InvalidOperationException("Invalid unit edit")
            };
            result = mutations.Apply(selected, accepted);
        }
        else
        {
            var selected = mutations.Select(edit.City!.Value);
            if (selected is null || selected.Owner != edit.Owner)
            {
                return new(false, "stale_target");
            }
            CityEdit accepted = edit.Kind switch
            {
                WorldEditKind.CitySize => new CityEdit.Size(edit.Value),
                WorldEditKind.CityRemoveWonders => new CityEdit.RemoveWonders(),
                WorldEditKind.CityClearUnrest => new CityEdit.ClearUnrest(),
                WorldEditKind.CityCopyImprovements => new CityEdit.CopyImprovements(edit.Source!.Value),
                WorldEditKind.CityShields => new CityEdit.Shields(edit.Value),
                WorldEditKind.CityObjective => new CityEdit.Objective(),
                _ => throw new InvalidOperationException("Invalid city edit")
            };
            result = mutations.Apply(selected, accepted);
        }
        if (result != ObjectEditResult.Applied)
        {
            return new(false, result switch
            {
                ObjectEditResult.StaleTarget => "stale_target",
                ObjectEditResult.Unavailable => "edit_unavailable",
                _ => "invalid_choice"
            });
        }
        state.Publish();
        return new(true, "");
    }
}
