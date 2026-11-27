using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>Authored native failure fixture: two ordinary cities, a human settler,
    /// Radio knowledge, and a human Temple/Library. No original-game evidence claim.</summary>
    public static byte[] DesktopHookFailureGame(byte[] input)
    {
        var saved = ClassicFiles.DecodeStoredSave(DesktopModifierGame(DesktopConquestGame(input, false)));
        int human = saved.Globals.SavedCurrentCiv;
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Units = new(saved.Units.Select((unit, index) => index == 0 ? unit with { Type = new(0) } : unit)),
            Civilizations = new(saved.Civilizations.Select((stored, index) =>
            {
                if (index != human) return stored;
                var civ = StateConversion.ToLive(stored);
                foreach (int advance in new[] { AdvanceIds.Radio, AdvanceIds.Writing })
                {
                    if (!civ.Advances.Contains(advance)) civ.NumAdvances++;
                    civ.Advances = civ.Advances.With(advance);
                }
                civ.UnitsActive[UnitTypeIds.Armor] = 0; civ.UnitsActive[0] = 1; civ.MilitaryCount = 0;
                return StateConversion.PreserveOpaque(StateConversion.ToStored(civ), stored);
            }))
        });
    }

    private const string HookRequirementFailureSource = "return {fortress=function(ctx) if ctx.known then error('private requirement') end return false end, content=function(ctx) return 0 end}";
    private const string HookLibraryFailureSource = "return {fortress=function(ctx) return ctx.known end, content=function(ctx) if not ctx.known then error('private library fact') end return 0 end}";
    private const string HookNavalFailureSource = "return {content=function(ctx) error('private naval fact') end}";
    private static void HookOwnerFailures() => HookGameplayFailures(new HookTestCompiler());
    private static void HookDiagnostic(CommandUpdate update, string hook, string site, CommandStatus status = CommandStatus.Failed)
    {
        Equal(status, update.Status); Equal("rule_hook_script_error", update.Code);
        Equal(new CommandValue.Text(hook), update.Result.Single(v => v.Name == "hook").Value);
        Equal(new CommandValue.Text(site), update.Result.Single(v => v.Name == "site").Value);
        Equal(new CommandValue.Text($"Rule hook '{hook}' at '{site}': script_error"), update.Result.Single(v => v.Name == "message").Value);
    }

    public static void HookGameplayFailures(IRuleHookCompiler compiler)
    {
        // Admission errors have no continuation or committed effect to retry.
        using (var runtime = new SessionRuntime(new(), new(1)))
        {
            runtime.RegisterCommand(CommandDefinitionFor(_ => throw new InvalidOperationException("Admission must reject")) with
            { Admit = (_, _, _) => throw new RuleHookException("gate", "admission", "script_error") });
            runtime.BeginClientSession(new()); var player = SessionClient(runtime);
            HookDiagnostic(player.Submit(CommandRequestFor()), "gate", "admission", CommandStatus.Rejected);
            Equal(false, runtime.AdvanceOne()); Equal(false, runtime.HasPendingCommands);
        }

        using (var fixture = new GeneratedOwnerFixture(4))
        {
            fixture.Services = fixture.Services with { Bundle = HookBundle(HookRequirementFailureSource).Load(), RuleHooks = compiler };
            using var owner = fixture.Start()!;
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
            var unit = owner.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
            var target = new UnitTarget(unit.Slot, unit.Token);
            ref var civilization = ref fixture.Loaded!.World.Civilizations[fixture.Loaded.World.Entities.Units.At(unit.Slot).Owner.Value];
            civilization.Advances = civilization.Advances.With(AdvanceIds.Radio);
            var before = SinglePlayerSnapshot.Capture(owner.Player); var random = fixture.Loaded!.GameplayRandom.Capture();
            for (int i = 0; i < 3; ++i) Throws<RuleHookException>(() => owner.Player.ObserveTerrainWorkChoices(target));
            Equal(before, SinglePlayerSnapshot.Capture(owner.Player)); Equal(random, fixture.Loaded.GameplayRandom.Capture());
            var result = DriveOwnedGame(owner, owner.Player, new(SinglePlayerSession.Work,
                new([new("unit", new CommandValue.Unit(target)), new("job", new CommandValue.Integer((int)UnitOrder.Fortress))])));
            HookDiagnostic(result, "fortress-gate", "terrain.fortress.technology");
            Equal(0, result.Committed.Count); Equal(unit.Orders, fixture.Loaded.World.Entities.Units.At(unit.Slot).Orders);
            Equal(false, owner.Stopped); Equal(false, owner.Busy); Equal(false, owner.AdvanceOne());
        }

        // C06/C03/F04: a failed sale retains its building removal, gold and sound;
        // a later failing turn stops the owner. Both failures replay without retries.
        byte[] initial = HookCitySave(electronics: false, library: true);
        var failureInput = HookBundle(HookLibraryFailureSource);
        failureInput.Manifest["hooks"]![1]!["inputs"]![0]!["fact"] = new JsonObject { ["hasBuilding"] = "building.library" };
        var failureBundle = failureInput.Load();
        LoadedOwnerFixture Fixture()
        {
            var fixture = new LoadedOwnerFixture { Bytes = initial };
            fixture.Services = fixture.Services with { Bundle = failureBundle, RuleHooks = compiler };
            return fixture;
        }
        using var source = Fixture(); using var game = source.Load().Game!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var selected = game.Player.OwnCities().Records.Single();
        int civilizationId = source.Candidate!.World.Entities.Cities.At(selected.Slot).Owner.Value;
        int treasury = source.Candidate.World.Civilizations[civilizationId].Gold;
        var sale = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Sell, new([
            new("city", new CommandValue.City(new(selected.Slot, selected.Token))), new("improvement", new CommandValue.Integer(BuildingIds.Library))])), stopAtInteraction: true);
        Equal(true, game.Player.Reply(sale.Interaction!.Id, 1).Accepted);
        Equal(true, game.AdvanceOne()); sale = RequiredResult(game.Player, sale.Correlation.Command);
        HookDiagnostic(sale, "colosseum-bonus", "building.colosseum.technology-content");
        Equal(false, BuildingQueries.HasBuilding(source.Candidate.World, selected.Slot, BuildingIds.Library));
        Equal(true, source.Candidate.World.Civilizations[civilizationId].Gold > treasury);
        Equal("city.transaction_sound", sale.Committed.Single().Name);
        Equal(false, game.Stopped); Equal(false, game.Busy); Equal(false, game.AdvanceOne());
        var ended = OwnedCommand(game, SinglePlayerSession.EndTurn);
        if (ended.Status == CommandStatus.Completed) ended = OwnedCommand(game, SinglePlayerSession.Advance);
        HookDiagnostic(ended, "colosseum-bonus", "building.colosseum.technology-content");
        Equal(true, game.Stopped); Equal(false, game.Busy);
        var snapshot = SinglePlayerSnapshot.Capture(game.Player); var stoppedRandom = source.Candidate.GameplayRandom.Capture();
        Equal(false, game.AdvanceOne()); Equal(snapshot, SinglePlayerSnapshot.Capture(game.Player));
        Equal(stoppedRandom, source.Candidate.GameplayRandom.Capture());
        Equal("session_stopped", OwnedCommand(game, SinglePlayerSession.Advance).Code);
        var tape = RoundTripOwnerTape(recorder.Capture());
        using var replay = Fixture(); using var replayed = replay.Load().Game!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => replay.Source.Storage);
        Equal(snapshot, SinglePlayerSnapshot.Capture(replayed.Player)); Equal(stoppedRandom, replay.Candidate!.GameplayRandom.Capture());

        // A failing naval status query clears the panel's previous observations and
        // retains a safe diagnostic. A later valid query can refresh normally.
        var input = HookBundle(HookNavalFailureSource); var descriptor = input.Manifest["hooks"]![1]!.DeepClone();
        descriptor["site"] = "unit.naval.nuclear-movement"; descriptor["id"] = "naval-status"; descriptor["inputs"] = new JsonArray();
        input.Manifest["hooks"] = new JsonArray(descriptor);
        using var naval = new GeneratedOwnerFixture(4);
        naval.Services = naval.Services with { Bundle = input.Load(), RuleHooks = compiler };
        using var navalGame = naval.Start()!;
        var panel = new SessionPanel(true); panel.Bind(navalGame.Player); Equal(null, panel.View.ObservationError);
        var sailor = navalGame.Player.OwnUnits().Records.First(); var worldNaval = naval.Loaded!.World;
        var originalType = worldNaval.Entities.Units.At(sailor.Slot).Type;
        var tables = naval.Loaded.Process.Rules.Definitions;
        var originalRule = tables.Units[originalType.Value];
        tables.Units[originalType.Value] = originalRule with { Domain = RuleDomain.Sea, Movement = 3 };
        var navalRandom = naval.Loaded.GameplayRandom.Capture();
        panel.Refresh();
        Equal("Rule hook 'naval-status' at 'unit.naval.nuclear-movement': script_error", panel.View.ObservationError);
        Equal(null, panel.View.Units); Equal(null, panel.View.Cities); Equal(null, panel.View.Map); Equal(null, panel.View.SinglePlayer);
        Equal(navalRandom, naval.Loaded.GameplayRandom.Capture()); Equal(false, navalGame.Stopped);
        tables.Units[originalType.Value] = originalRule; panel.Refresh();
        Equal(null, panel.View.ObservationError); Equal(true, panel.View.SinglePlayer is not null);
    }
}
