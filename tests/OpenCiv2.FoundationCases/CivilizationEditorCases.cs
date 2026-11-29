using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §§2,3,6: accepted scalar edits retain their own domains, not normal gameplay gates.
    private static void EditorCivilizationValues()
    {
        var f = new RevelationFixture(); var w = f.World;
        w.Globals.CivsAlive = CivilizationSet.Only(1).With(3);
        var editor = new CivilizationEditor(w, f.Process.Rules);
        foreach (var (input, expected) in new[] { (int.MinValue, 0), (-1, 0), (1234, 1234), (30001, 30000), (int.MaxValue, 30000) })
        {
            Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.Treasury(input)));
            Equal(expected, w.Civilizations[1].Gold);
        }
        w.Civilizations[3].Attitude[1] = 42; w.Civilizations[3].LastContactTurn[1] = 43;
        foreach (var (input, narrowByte, narrowShort) in new[] { (-1, 255, -1), (32768, 0, -32768), (65537, 1, 1), (511, 255, 511) })
        {
            Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.Attitude(new(3), input)));
            Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.Reputation(input)));
            Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.LastContact(new(3), input)));
            Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.ResearchProgress(input)));
            Equal((byte)narrowByte, w.Civilizations[1].Attitude[3]); Equal((byte)narrowByte, w.Civilizations[1].Reputation);
            Equal((short)narrowShort, w.Civilizations[1].LastContactTurn[3]); Equal((short)narrowShort, w.Civilizations[1].ResearchProgress);
            Equal((byte)42, w.Civilizations[3].Attitude[1]); Equal((short)43, w.Civilizations[3].LastContactTurn[1]);
        }
        w.Civilizations[1].Researching = 7; w.Civilizations[1].DiploRequestCount = 6;
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.ClearResearch()));
        Equal((short)-1, w.Civilizations[1].Researching); Equal((short)511, w.Civilizations[1].ResearchProgress);
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.ClearAudienceRequests()));
        Equal((sbyte)0, w.Civilizations[1].DiploRequestCount);
        foreach (byte invalid in new byte[] { 0, 2, 8, 255 })
        {
            Equal(ObjectEditResult.Unavailable, editor.Apply(new(invalid), new CivilizationEdit.Treasury(0)));
            Equal(ObjectEditResult.InvalidChoice, editor.Apply(new(1), new CivilizationEdit.Attitude(new(invalid), 0)));
        }
        Equal(30000, w.Civilizations[1].Gold); Equal((byte)255, w.Civilizations[1].Attitude[3]);
        w.Globals.Turn = -300;
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.ResetContactClocks()));
        for (int from = 0; from < 8; ++from)
            for (int to = 0; to < 8; ++to)
                Equal((short)-300, w.Civilizations[from].LastContactTurn[to]);
    }

    // S03 §6 + V04 §3: all checkbox combinations, asymmetric history and unilateral final stores.
    private static void EditorCivilizationTreaties()
    {
        var f = new RevelationFixture(); var w = f.World;
        w.Globals.CivsAlive = CivilizationSet.Only(1).With(3);
        var editor = new CivilizationEditor(w, f.Process.Rules);
        foreach (bool history in new[] { false, true })
            for (int bits = 0; bits < 128; ++bits)
            {
                bool Has(int bit) => (bits & (1 << bit)) != 0;
                var choices = new EditorTreaties(Has(0), Has(1), Has(2), Has(3), Has(4), Has(5), Has(6));
                Relationship initial = new()
                {
                    Contact = history,
                    Ceasefire = history,
                    Peace = history,
                    Alliance = history,
                    War = history,
                    HostileIntent = true,
                    BrokenTreaty = true,
                    Aggressor = history,
                    SneakAttack = history,
                    Fighting = history,
                    WarThisTurn = history,
                    Vendetta = history,
                    Embassy = !history,
                    NuclearThreat = true,
                    Tribute = true,
                    MetThisTurn = true
                };
                w.Civilizations[1].Treaties[3] = initial;
                w.Civilizations[3].Treaties[1] = initial with { Vendetta = !history, Embassy = history };
                w.Civilizations[1].Treaties[2] = initial;
                Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.Treaties(new(3), choices)));
                var expected = initial with
                {
                    Contact = choices.Contact,
                    War = choices.War,
                    Ceasefire = !choices.War && choices.Ceasefire,
                    Peace = !choices.War && (choices.Peace || choices.Alliance),
                    Alliance = !choices.War && choices.Alliance,
                    HostileIntent = false,
                    BrokenTreaty = false,
                    Aggressor = history && choices.War && choices.Contact,
                    SneakAttack = history && choices.War && choices.Contact,
                    Fighting = history && (choices.War || !(choices.Ceasefire || choices.Peace || choices.Alliance)),
                    WarThisTurn = history || choices.War,
                    Vendetta = choices.Vendetta,
                    Embassy = choices.Embassy
                };
                Equal(expected, w.Civilizations[1].Treaties[3]);
                Equal(expected with { Vendetta = !history, Embassy = history }, w.Civilizations[3].Treaties[1]);
                Equal(initial, w.Civilizations[1].Treaties[2]);
            }
        Equal(ObjectEditResult.InvalidChoice, editor.Apply(new(1), new CivilizationEdit.Treaties(new(3), null!)));
        // The ordinary picker does not exclude its current civilization.
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.Treaties(new(1), new(true, false, false, true, false, true, false))));
        Equal(new Relationship { Contact = true, Peace = true, Alliance = true, Vendetta = true }, w.Civilizations[1].Treaties[1]);
    }

    private static void EditorCivilizationKnowledge()
    {
        var f = new RevelationFixture(); var w = f.World;
        w.Globals.CivsAlive = CivilizationSet.Only(1).With(3);
        var editor = new CivilizationEditor(w, f.Process.Rules);
        var knowledge = default(AdvanceSet).With(0).With(63).With(64).With(89).With(99);
        w.Civilizations[3].Advances = knowledge; w.Civilizations[3].NumAdvances = 77;
        ref var destination = ref w.Civilizations[1];
        destination.Advances = default(AdvanceSet).With(2); destination.NumAdvances = 19;
        destination.FutureTechs = 7; destination.Researching = 4; destination.ResearchProgress = 123;
        destination.AdvanceSource[63] = 5;
        w.Globals.AdvanceKnownBy[0] = CivilizationSet.Only(3); w.Globals.FirstDiscoverer[0] = 3;
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.CopyKnowledge(new(3))));
        Equal(knowledge, destination.Advances); Equal((byte)4, destination.NumAdvances);
        Equal((byte)7, destination.FutureTechs); Equal((short)4, destination.Researching); Equal((short)123, destination.ResearchProgress);
        Equal((byte)5, destination.AdvanceSource[63]); Equal((byte)77, w.Civilizations[3].NumAdvances);
        Equal(CivilizationSet.Only(3), w.Globals.AdvanceKnownBy[0]); Equal((byte)3, w.Globals.FirstDiscoverer[0]);
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.CopyKnowledge(new(1))));
        Equal(knowledge, destination.Advances); Equal((byte)4, destination.NumAdvances);
        w.Civilizations[3].Advances = default;
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.CopyKnowledge(new(3))));
        Equal(default(AdvanceSet), destination.Advances); Equal((byte)0, destination.NumAdvances);
    }

    private static void EditorCivilizationGender()
    {
        var f = new RevelationFixture(); var w = f.World;
        w.Globals.CivsAlive = CivilizationSet.Only(1).With(3);
        var editor = new CivilizationEditor(w, f.Process.Rules);
        w.Civilizations[1].Tribe = w.Civilizations[3].Tribe = 20;
        w.Civilizations[3].LeaderPortrait = 7;
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.Gender()));
        Equal(true, w.Civilizations[1].Flags.FemaleLeader); Equal(true, f.Process.Rules.Leaders[20].Female);
        Equal((byte)41, w.Civilizations[1].LeaderPortrait);
        Equal(false, w.Civilizations[3].Flags.FemaleLeader); Equal((byte)7, w.Civilizations[3].LeaderPortrait);
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.Gender()));
        Equal(false, w.Civilizations[1].Flags.FemaleLeader); Equal(false, f.Process.Rules.Leaders[20].Female);
        Equal((byte)20, w.Civilizations[1].LeaderPortrait);
        foreach (short invalid in new short[] { -1, 21, short.MaxValue })
        {
            w.Civilizations[1].Tribe = invalid;
            Equal(ObjectEditResult.Unavailable, editor.Apply(new(1), new CivilizationEdit.Gender()));
            Equal(false, w.Civilizations[1].Flags.FemaleLeader); Equal((byte)20, w.Civilizations[1].LeaderPortrait);
        }
    }

    // S03 §3/F04 §5: narrowing precedes conversion; launch adjustments use the live globals.
    private static void EditorTurnCalendar()
    {
        var f = new RevelationFixture(); var w = f.World;
        var editor = new CivilizationEditor(w, f.Process.Rules);
        w.Globals.Status.Scenario = true; w.Globals.FirstLaunchTurn = -1;
        w.Scenario.StartYear = 100; w.Scenario.YearIncrement = 5;
        editor.SetTurn(65540, ClassicCalendar); Equal((short)4, w.Globals.Turn); Equal((short)119, w.Globals.Year);
        w.Scenario.YearIncrement = -12;
        editor.SetTurn(10, ClassicCalendar); Equal((short)219, w.Globals.Year);
        w.Globals.FirstLaunchTurn = 4;
        editor.SetTurn(10, ClassicCalendar); Equal((short)153, w.Globals.Year);
        w.Globals.FirstLaunchTurn = -1; w.Scenario.YearIncrement = 5;
        editor.SetTurn(10000, ClassicCalendar); Equal((short)-15437, w.Globals.Year);
        editor.SetTurn(65535, ClassicCalendar); Equal((short)-1, w.Globals.Turn); Equal((short)94, w.Globals.Year);
        w.Globals.Status.Scenario = false;
        editor.SetTurn(0, ClassicCalendar); Equal((short)-4000, w.Globals.Year);
        Throws<ArgumentNullException>(() => editor.SetTurn(8, null!)); Equal((short)0, w.Globals.Turn);
    }
}
