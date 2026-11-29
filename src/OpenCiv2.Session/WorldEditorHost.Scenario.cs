using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal WorldEditorScenario? InspectEditorScenario()
    {
        var status = EditorStatus;
        if (!status.Available || !status.Enabled)
        {
            return null;
        }

        var world = state.World;
        var settings = world.Scenario;
        var flags = settings.Flags;
        int total = 0, owned = 0;
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            ref readonly var city = ref world.Entities.Cities.Storage[i];
            if (!city.Token.Occupied)
            {
                continue;
            }

            total = unchecked(total + state.SinglePlayer!.Score.ObjectiveValue(new((ushort)i)));
            if (city.Owner.Value == settings.ObjectiveCiv)
            {
                owned = unchecked(owned + state.SinglePlayer!.Score.ObjectiveValue(new((ushort)i)));
            }
        }
        return new(state.Revision, world.Globals.Status.Scenario, settings.Name, world.Globals.Turn, world.Globals.Year,
            settings.TechnologyParadigm, settings.YearIncrement, settings.StartYear, settings.MaximumTurns, settings.ObjectiveCiv,
            new(Enumerable.Range(0, 4).Select(i => settings.VictoryThresholds[i])),
            new(flags.RevolutionRestriction, flags.ObjectiveVictory, flags.WonderObjectives, flags.WholeMapReveal,
                flags.GovernmentLock, flags.NoConquestTechnology, flags.NoPollution, flags.HistoricalAi), total, owned,
            new(Enumerable.Range(0, EntityLimits.Civilizations).Select(c => new EditorObjectiveCivilization(new((byte)c),
                c == 0 ? "None" : CivilizationText.Adjective(world, state.Process.Rules, c)))));
    }
    internal InputReceipt ApplyEditor(ScenarioWorldEdit edit)
    {
        var status = EditorStatus;
        if (!status.Available)
        {
            return new(false, "editor_busy");
        }

        if (!status.Enabled)
        {
            return new(false, "editor_disabled");
        }

        if (state.Revision == ulong.MaxValue)
        {
            return new(false, "revision_exhausted");
        }

        if (edit.Revision != state.Revision)
        {
            return new(false, "stale_target");
        }

        var result = new ScenarioParameterEditor(state.World, state.SinglePlayer!.EditorCalendar).Apply(edit.Kind, edit.Value, edit.Text);
        if (result != ObjectEditResult.Applied)
        {
            return new(false, result == ObjectEditResult.Unavailable ? "edit_unavailable" : "invalid_edit");
        }

        state.Publish();
        return new(true, "");
    }
}
