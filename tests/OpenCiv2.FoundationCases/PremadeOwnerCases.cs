using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>Authored raw-map fixture from an implementation-generated save.
    /// Existing cities/units supply tribe hints; dirty radius metadata tests F05 clearing.</summary>
    public static byte[] DesktopPremadeMap(byte[] input)
    {
        var saved = ClassicFiles.DecodeStoredSave(input);
        short[] x = Enumerable.Repeat((short)-1, RuleLimits.Tribes).ToArray(), y = (short[])x.Clone();
        for (int civ = 1; civ < EntityLimits.Civilizations; ++civ)
        {
            var city = saved.Cities.FirstOrDefault(c => c.Owner.Value == civ);
            var unit = saved.Units.FirstOrDefault(u => u.Token.Occupied && u.Owner.Value == civ && u.Type.Value == 0);
            if (city is null && unit is null) { continue; }
            int tribe = saved.Civilizations[civ].Tribe;
            x[tribe] = city?.X ?? unit!.X; y[tribe] = city?.Y ?? unit!.Y;
        }
        return ClassicFiles.EncodeRawMap(new(saved.Map.Header, new(x), new(y),
            new(saved.Map.Tiles.Select(tile => tile with { RadiusOther = 31 })), new([])));
    }

    // F05 §§2–5/8 and W02 retained-map finalization through the actual owner/session.
    private static void PremadeOwnerStartsAndPlay()
    {
        foreach (bool flat in new[] { false, true })
        {
            using var original = new GeneratedOwnerFixture(4);
            original.Entry.Players.CustomRules(new(FlatWorld: flat, NoRestart: true));
            using var active = original.Start()!;
            Equal(CoreSaveStatus.Success, active.SaveClassic("terrain.SAV", original.Storage));
            var rawBytes = DesktopPremadeMap(original.Files["terrain.SAV"]);
            var raw = ClassicFiles.DecodeRawMap(rawBytes);
            var before = SinglePlayerSnapshot.Capture(active.Player);
            using var next = new GeneratedOwnerFixture(4);
            next.Entry.MapBytes = rawBytes;
            int patterns = 0, hints = 0;
            next.Entry.Size.Preset = _ => throw new InvalidOperationException("Premade setup must not ask for size");
            next.Entry.Players.Advanced = defaults => { Equal(flat, defaults.FlatWorld); return new(0, defaults with { NoRestart = true }); };
            next.Services = next.Services with
            {
                Setup = next.Services.Setup with
                {
                    Premade = next.Services.Setup.Premade! with
                    {
                        Choices = new(() => { ++patterns; return 1; }, () => { ++hints; return 1; }, () => throw new InvalidOperationException("Retained seed must not read clock"))
                    }
                }
            };
            using var game = SinglePlayerGame.StartNew(new(960), new(99, 100), active.Preferences,
                NewWorldChoice.Premade, next.Services, "premade-owner")!;
            Equal(true, game.Ready); Equal(1, patterns); Equal(1, hints);
            var world = next.Loaded!.World;
            Equal(raw.Header.Width, (short)world.Map.Geometry.Width); Equal(raw.Header.Height, (short)world.Map.Geometry.Height);
            Equal(raw.Header.Seed, world.Map.PatternSeed); Equal(flat, world.Globals.Rules.FlatWorld);
            Equal(false, world.Globals.Status.SmallMap); Equal(false, world.Globals.Status.LargeMap);
            int tribe = world.Civilizations[4].Tribe;
            Equal(true, game.Player.OwnUnits().Records.Any(unit => unit.Position == new MapPoint(raw.StartX[tribe], raw.StartY[tribe])));
            Equal(CoreSaveStatus.Success, game.SaveClassic("premade.SAV", next.Storage));
            var saved = ClassicFiles.DecodeStoredSave(next.Files["premade.SAV"]);
            Equal(true, saved.Map.Tiles.All(tile => tile.RadiusOther == 0));
            Equal(0, saved.Cities.Count); Equal(before, SinglePlayerSnapshot.Capture(active.Player));
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            var settler = game.Player.OwnUnits().Records.First(unit => unit.Type.Value == 0);
            Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Found,
                new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))]))).Status);
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
            Equal(1L, game.CompletedRounds); Equal(1, game.Player.OwnCities().Records.Count);
        }
    }

    private static void PremadeOwnerFailureAndChoices()
    {
        using var original = new GeneratedOwnerFixture(4); using var active = original.Start()!;
        Equal(CoreSaveStatus.Success, active.SaveClassic("terrain.SAV", original.Storage));
        var rawBytes = DesktopPremadeMap(original.Files["terrain.SAV"]);
        var before = SinglePlayerSnapshot.Capture(active.Player);
        using var f = new GeneratedOwnerFixture(4);
        SinglePlayerGame? Start(ulong id) => SinglePlayerGame.StartNew(new(id), new(99, 100), active.Preferences,
            NewWorldChoice.Premade, f.Services, "premade-owner");
        f.Entry.SelectedMap = null; Equal(null, Start(961)); Equal(0, f.ContentLoads);
        f.Entry.SelectedMap = "authored.mp"; f.Entry.MapBytes = [1, 2]; Equal(null, Start(962)); Equal(0, f.ContentLoads);
        f.Entry.MapBytes = rawBytes;
        int ticks = 0;
        f.Services = f.Services with
        {
            Setup = f.Services.Setup with
            {
                Premade = f.Services.Setup.Premade! with { Choices = new(() => 0, () => 0, () => { ++ticks; return 0x8002; }) },
                StopMenuSound = () => { }
            }
        };
        var content = f.Services.LoadGameplay;
        f.Services = f.Services with
        {
            LoadGameplay = (runtime, starts) =>
        { Equal(new StartingPositions(), starts); return content(runtime, starts); }
        };
        using var game = Start(963)!;
        Equal(1, ticks); Equal((ushort)2, f.Loaded!.World.Map.PatternSeed);
        Equal(before, SinglePlayerSnapshot.Capture(active.Player));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
    }
}
