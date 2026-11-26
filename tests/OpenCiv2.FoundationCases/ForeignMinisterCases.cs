using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P07 admission / N01 live setting / F06 full signed-word import and export.
    private static void ForeignMinisterHumanAdmission()
    {
        foreach (short setting in new short[] { 0, 1, -1, 256 })
            foreach (bool actorHuman in new[] { false, true })
                foreach (bool targetHuman in new[] { false, true })
                    foreach (var difficulty in new[] { Difficulty.Chieftain, Difficulty.Prince })
                    {
                        var f = new StanceFixture(); var w = f.World;
                        byte[] bytes = new byte[1172];
                        System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(0x138), setting);
                        w.Multiplayer.Saved = StateConversion.ToLive(ClassicRecords.DecodeMultiplayerRecord(bytes));
                        Equal(setting, w.Multiplayer.Saved.ShowHumanStarts);
                        Sequence(bytes, ClassicRecords.Encode(StateConversion.ToStored(w.Multiplayer.Saved)));
                        w.Globals.CivsAlive = CivilizationSet.Only(1).With(2);
                        w.Globals.HumanPlayers = default;
                        if (actorHuman) w.Globals.HumanPlayers = w.Globals.HumanPlayers.With(1);
                        if (targetHuman) w.Globals.HumanPlayers = w.Globals.HumanPlayers.With(2);
                        w.Globals.Difficulty = difficulty;
                        bool expected = actorHuman && targetHuman && (setting != 0 || difficulty == Difficulty.Chieftain);
                        var reports = Reports(f);
                        foreach (var mode in new[] { GameMode.SinglePlayer, GameMode.Hotseat, GameMode.Tcp })
                        {
                            w.Globals.Multiplayer = mode;
                            w.Multiplayer.Saved.ChatFromStart = true;
                            f.Data.Process.MultiplayerPreferences.ShowHumanStarts = true;
                            Sequence(expected ? new[] { 2 } : [], reports.ForeignContactCandidates(1));
                        }
                        w.Globals.Multiplayer = GameMode.SinglePlayer;
                        w.Diplomacy.Attitude = 987;
                        var report = reports.PrepareForeignMinister(1, "foreign");
                        Equal(expected ? 1 : 0, report.Contacts.Count);
                        Equal(expected, w.Diplomacy.Attitude != 987); // Excluded targets are never appraised.
                        Equal(false, w.Civilizations[1].Treaties[2].Contact);
                        if (expected) Equal((int?)null, report.Contacts[0].Gold);
                    }
    }

    private static void ForeignMinisterContactsAndDisclosure()
    {
        var f = new StanceFixture(); var w = f.World; var reports = Reports(f);
        w.Globals.CivsAlive = CivilizationSet.Only(1).With(2).With(3);
        w.Globals.HumanPlayers = CivilizationSet.Only(1);
        w.Civilizations[2].Treaties[1].Contact = true;
        Sequence(Array.Empty<int>(), reports.ForeignContactCandidates(1));
        w.Civilizations[1].Treaties[2].Contact = true;
        Sequence(new[] { 2 }, reports.ForeignContactCandidates(1));
        w.Civilizations[2].Gold = 123; w.Civilizations[2].MilitaryCount = 17;
        w.Civilizations[1].Treaties[2].Embassy = true;
        w.Globals.Difficulty = Difficulty.Warlord;
        var report = reports.PrepareForeignMinister(1, "foreign");
        Equal((int?)123, report.Contacts[0].Gold); Equal((int?)17, report.Contacts[0].MilitaryCount);
        w.Civilizations[2].Gold = 456;
        Equal((int?)123, report.Contacts[0].Gold); // Retained facts do not reappraise on reads.
        w.Globals.Difficulty = Difficulty.Prince;
        Equal((int?)null, reports.PrepareForeignMinister(1, "refresh").Contacts[0].MilitaryCount);
        w.Civilizations[1].Treaties[2] = default;
        w.Globals.Status.Scored = true;
        Sequence(new[] { 2, 3 }, reports.ForeignContactCandidates(1));
        w.Globals.Status.Scored = false;
        w.Globals.WonderCity[WonderIds.UnitedNations] = BuildingQueries.Destroyed;
        Sequence(new[] { 2, 3 }, reports.ForeignContactCandidates(1));
        w.Globals.WonderCity[WonderIds.UnitedNations] = BuildingQueries.Unbuilt;
        f.Data.AddCity(0, 1, new(8, 6));
        w.Globals.WonderCity[WonderIds.MarcoPolo] = 0;
        Equal(true, reports.PrepareForeignMinister(1, "wonder").HasIntelligence);
        w.Globals.CivsAlive = CivilizationSet.Only(1).With(3);
        Sequence(new[] { 3 }, reports.ForeignContactCandidates(1));
        Equal(true, reports.PrepareForeignMinister(1, "dead").Contacts.All(c => c.Contact.Civilization == 3));
    }
}
