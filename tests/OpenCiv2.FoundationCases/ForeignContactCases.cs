using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static (int Actor, int Other) PrepareForeignContact(SinglePlayerGame game, SessionRuntime runtime)
    {
        if (!game.NeedsInput) OwnedCommand(game, SinglePlayerSession.Advance);
        var world = runtime.World; int actor = game.Player.Identity.Observer.Value;
        int other = Enumerable.Range(1, 7).First(c => c != actor && world.Globals.CivsAlive.Contains(c));
        world.Events.Collection.Reset(); world.Events.Loaded = true;
        world.Globals.WonderCity[WonderIds.UnitedNations] = BuildingQueries.Destroyed;
        world.Civilizations[actor].Treaties[other] = world.Civilizations[other].Treaties[actor] = default;
        world.Multiplayer.Saved.AutoplayActive = false;
        return (actor, other);
    }
    private static CommandId OpenForeignContact(SinglePlayerGame game)
    {
        var command = game.Player.Submit(new(SinglePlayerSession.Foreign, new([]))).Correlation.Command;
        Equal(true, game.AdvanceOne());
        Equal(true, RequiredResult(game.Player, command).Interaction!.Spec.Prompt.StartsWith("Foreign Minister"));
        return command;
    }
    private static void ForeignReply(SinglePlayerGame game, CommandId command, int choice)
    { Equal(true, game.Player.Reply(RequiredInteraction(game.Player, command), choice).Accepted); Equal(true, game.AdvanceOne()); }

    private static void ForeignContactScenarioVeto()
    {
        WithOrdinaryOwner(Check); WithNativeEncyclopediaOwner(Check);
        void Check(SinglePlayerGame game, SessionRuntime runtime)
        {
            var (actor, other) = PrepareForeignContact(game, runtime); var world = runtime.World;
            // Anybody+Human does not match, even though the supplied actor is human.
            var skipped = NegotiationEvent(world, -2, other, 1, 4);
            skipped.Values.Actions.ChangeMoney = true; skipped.Values.MoneyReceiverCiv = actor; skipped.Values.MoneyAmount = 999;
            var veto = NegotiationEvent(world, -2, other, 2, 4);
            veto.Values.Actions = new() { ChangeMoney = true, Text = true, JustOnce = true };
            veto.Values.MoneyReceiverCiv = actor; veto.Values.MoneyAmount = 11;
            veto.SetString(4, new("Before contact publication"));
            NegotiationEvent(world, actor, other, deny: false);
            world.Civilizations[other].UnitsActive[UnitTypeIds.NuclearMissile] = 1;
            int gold = world.Civilizations[actor].Gold;
            var command = OpenForeignContact(game); ForeignReply(game, command, 16 + other);
            var question = RequiredResult(game.Player, command).Interaction!;
            Equal("Before contact publication", question.Spec.Prompt);
            Equal(gold + 11, world.Civilizations[actor].Gold);
            Equal(false, world.Civilizations[actor].Treaties[other].Contact || world.Civilizations[other].Treaties[actor].Contact);
            Equal(true, world.Civilizations[other].Treaties[actor].NuclearThreat); // Earlier report effects survive.
            var observer = SessionClient(runtime, (byte)other);
            Equal(null, observer.Result(command)); Equal(false, observer.Reply(question.Id, 0).Accepted);
            var before = NativeWorldCodec.Encode(world, runtime.Process); var random = runtime.GameplayRandom.Capture();
            for (int i = 0; i < 3; ++i) { Equal(false, runtime.AdvanceOne()); Equal(question, RequiredResult(game.Player, command).Interaction); }
            Sequence(before, NativeWorldCodec.Encode(world, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
            veto.Values.DenyNegotiation = false; // The caller already captured the veto before its actions.
            Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
            Equal("Scenario rules prohibit this negotiation.", RequiredResult(game.Player, command).Interaction!.Spec.Prompt);
            ForeignReply(game, command, 0); Equal(CommandStatus.Completed, RequiredResult(game.Player, command).Status);
            Equal(false, world.Civilizations[actor].Treaties[other].Contact || world.Diplomacy.AiMeetingActive);
            Equal(true, veto.Values.Actions.Consumed); Equal(gold + 11, world.Civilizations[actor].Gold);
            veto.Values.DenyNegotiation = true;
            command = OpenForeignContact(game); ForeignReply(game, command, 16 + other);
            Equal("Scenario rules prohibit this negotiation.", RequiredResult(game.Player, command).Interaction!.Spec.Prompt);
            Equal(gold + 11, world.Civilizations[actor].Gold); // Consumed actions do not remove the veto.
            ForeignReply(game, command, 0); Equal(CommandStatus.Completed, RequiredResult(game.Player, command).Status);
            Equal(false, world.Civilizations[actor].Treaties[other].Contact);
        }
    }

    private static void ForeignContactOrderedAudienceGate()
    {
        WithOrdinaryOwner(Check); WithNativeEncyclopediaOwner(Check);
        void Check(SinglePlayerGame game, SessionRuntime runtime)
        {
            var (actor, other) = PrepareForeignContact(game, runtime); var world = runtime.World;
            var entry = NegotiationEvent(world, actor, other, deny: false);
            entry.Values.Actions = new() { ChangeMoney = true, Text = true };
            entry.Values.MoneyReceiverCiv = actor; entry.Values.MoneyAmount = 7;
            entry.SetString(4, new("Negotiation permission boundary"));
            int gold = world.Civilizations[actor].Gold;
            var command = OpenForeignContact(game); ForeignReply(game, command, 16 + other);
            Equal("Negotiation permission boundary", RequiredResult(game.Player, command).Interaction!.Spec.Prompt);
            Equal(gold + 7, world.Civilizations[actor].Gold); Equal(false, world.Civilizations[actor].Treaties[other].Contact);
            entry.Values.DenyNegotiation = true;
            ForeignReply(game, command, 0);
            Equal("Negotiation permission boundary", RequiredResult(game.Player, command).Interaction!.Spec.Prompt);
            Equal(gold + 14, world.Civilizations[actor].Gold);
            Equal(true, world.Civilizations[actor].Treaties[other].Contact && world.Civilizations[other].Treaties[actor].Contact);
            Equal(false, world.Civilizations[actor].Treaties[other].RecentContact || world.Civilizations[other].Treaties[actor].RecentContact);
            ForeignReply(game, command, 0);
            var result = RequiredResult(game.Player, command);
            Equal(CommandStatus.Completed, result.Status); Equal(0, result.Result.Count);
            Sequence(new[] { "diplomacy.contact.established", "diplomacy.audience.completed" }, result.Committed.Select(e => e.Name));
            Equal(new CommandValue.Boolean(true), result.Committed[1].Values.Single(v => v.Name == "scenarioDenied").Value);
            Equal(false, world.Diplomacy.AiMeetingActive); Equal(gold + 14, world.Civilizations[actor].Gold);
        }
    }

    private static void ForeignContactActualConversation()
    {
        WithOrdinaryOwner(Check); WithNativeEncyclopediaOwner(Check);
        void Check(SinglePlayerGame game, SessionRuntime runtime)
        {
            var (actor, other) = PrepareForeignContact(game, runtime); var world = runtime.World;
            world.Events.Loaded = false;
            NegotiationEvent(world, actor, other); // An unloaded event cannot veto either caller.
            world.Civilizations[actor].Treaties[other] = world.Civilizations[other].Treaties[actor] = new() { Alliance = true, Peace = true };
            world.Civilizations[other].Attitude[actor] = 0;
            world.Civilizations[other].DiploRequestCount = 0;
            world.Civilizations[actor].Gold = 200; world.Civilizations[other].Gold = 300;
            var command = OpenForeignContact(game); ForeignReply(game, command, 16 + other);
            for (int i = 0; i < 100 && RequiredResult(game.Player, command).Interaction?.Spec.Prompt.StartsWith("Speak with") != true; ++i)
            {
                var step = RequiredResult(game.Player, command);
                if (step.Status.Terminal()) throw new InvalidOperationException("Audience ended before conversation: " + step.Code);
                if (step.Interaction is { } question)
                    ForeignReply(game, command, question.Spec.Choices.Contains(0) ? 0 : question.Spec.Choices[0]);
                else Equal(true, game.AdvanceOne());
            }
            Equal(true, RequiredResult(game.Player, command).Interaction!.Spec.Prompt.StartsWith("Speak with"));
            Equal(true, world.Civilizations[actor].Treaties[other].Contact && world.Civilizations[other].Treaties[actor].Contact);
            ForeignReply(game, command, 8); ForeignReply(game, command, 2);
            var amounts = RequiredResult(game.Player, command).Interaction!.Spec.Choices;
            int amount = amounts.First(value => value > 0);
            int beforeActor = world.Civilizations[actor].Gold, beforeOther = world.Civilizations[other].Gold;
            ForeignReply(game, command, amount);
            Equal(beforeActor - amount, world.Civilizations[actor].Gold); Equal(beforeOther + amount, world.Civilizations[other].Gold);
            Equal(true, RequiredResult(game.Player, command).Interaction!.Spec.Prompt.StartsWith("Speak with"));
            Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
            Equal(CommandStatus.Completed, RequiredResult(game.Player, command).Status);
            Equal(false, world.Diplomacy.AiMeetingActive); Equal(beforeActor - amount, world.Civilizations[actor].Gold);
        }
    }

    private static void ForeignContactVanishedParticipant()
    {
        WithOrdinaryOwner(Check); WithNativeEncyclopediaOwner(Check);
        void Check(SinglePlayerGame game, SessionRuntime runtime)
        {
            var (actor, other) = PrepareForeignContact(game, runtime); var world = runtime.World;
            var entry = NegotiationEvent(world, actor, other, deny: false);
            entry.Values.Actions = new() { ChangeMoney = true, Text = true };
            entry.Values.MoneyReceiverCiv = actor; entry.Values.MoneyAmount = 7;
            entry.SetString(4, new("Before the meeting"));
            int gold = world.Civilizations[actor].Gold;
            var command = OpenForeignContact(game);
            world.Globals.CivsAlive = world.Globals.CivsAlive.With(other, false);
            ForeignReply(game, command, 16 + other);
            Equal(CommandStatus.Failed, RequiredResult(game.Player, command).Status);
            Equal("civilization_not_available", RequiredResult(game.Player, command).Code);
            Equal(gold, world.Civilizations[actor].Gold);
            world.Globals.CivsAlive = world.Globals.CivsAlive.With(other);
            command = OpenForeignContact(game); ForeignReply(game, command, 16 + other);
            Equal("Before the meeting", RequiredResult(game.Player, command).Interaction!.Spec.Prompt);
            world.Globals.CivsAlive = world.Globals.CivsAlive.With(other, false);
            ForeignReply(game, command, 0);
            Equal(CommandStatus.Failed, RequiredResult(game.Player, command).Status);
            Equal("civilization_not_available", RequiredResult(game.Player, command).Code);
            Equal(gold + 7, world.Civilizations[actor].Gold);
            Equal(false, world.Civilizations[actor].Treaties[other].Contact || world.Diplomacy.AiMeetingActive);
        }
    }
}
