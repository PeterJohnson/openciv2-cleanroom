using System.Security.Cryptography;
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
    private sealed class ForeignCheckpointFixture : IDisposable
    {
        internal EventFixture F { get; }
        internal ForeignMinisterOperation Operation { get; private set; }
        internal OperationContext Context { get; }
        internal OperationStep? Step;
        private DiplomaticReports Reports { get; }
        internal ForeignCheckpointFixture(bool audience = false)
        {
            F = new(choices: audience ? [GreetingChoice("foreign/1/1/2/audience/emissary/greet")] : []);
            var w = F.World;
            w.Globals.Multiplayer = GameMode.SinglePlayer; w.Globals.HumanPlayers = CivilizationSet.Only(1);
            w.Globals.CivsAlive = CivilizationSet.Only(1).With(2); w.Multiplayer.LocalHuman = 1;
            w.Globals.WonderCity[WonderIds.UnitedNations] = BuildingQueries.Destroyed;
            w.Civilizations[1].Treaties[2] = w.Civilizations[2].Treaties[1] = new() { Contact = true, Embassy = true, Peace = true, Alliance = true };
            w.Civilizations[2].Attitude[1] = 0; w.Civilizations[2].DiploRequestCount = 0;
            w.Civilizations[1].Gold = 200; w.Civilizations[2].Gold = 300;
            w.Civilizations[2].Advances = default(AdvanceSet).With(1).With(2);
            w.Civilizations[2].Researching = 1;
            F.Data.Rules.Advances[1] = F.Data.Rules.Advances[1] with { Enabled = true, Category = (AdvanceCategory)255, Epoch = (AdvanceEpoch)254 };
            Reports = new(w, F.Data.Process.Rules, F.Contact.F.C.Stance);
            Context = F.Context() with { PlayerActor = new(new(1), new(1)), Correlation = new(new(1), new(1), new(1)) };
            Operation = new(Reports, Contact);
        }
        private InteractionSpec Intelligence(EmissaryIntelligence value) => new SinglePlayerIntelligence(Reports,
            c => new((ulong)c), () => "checkpoint/intelligence", () => { }).Emissary(value);
        private ForeignContactOperation Contact(int target, string call) => new(1, target, F.Permissions, F.Contact.F.Service,
            c => new((ulong)c), Intelligence, call);
        internal void Resume(int? choice = null) => Step = Operation.Resume(Context,
            choice is null ? new() : new(OperationInputKind.Choice, choice));
        internal ForeignMinisterOperationState Replace()
        {
            var saved = Operation.Capture();
            byte[] bytes = NativeScenarioOwnerStateCodec.EncodeForeignMinister(saved);
            var decoded = NativeScenarioOwnerStateCodec.DecodeForeignMinister(bytes);
            Equal(saved, decoded); BytesEqual(bytes, NativeScenarioOwnerStateCodec.EncodeForeignMinister(decoded));
            Operation.Dispose();
            F.World.Events.Collection.Restore(F.World.Events.Collection.Capture());
            var before = NativeWorldCodec.Encode(F.World, F.Data.Process); var random = F.Contact.F.T.T.Random.Capture();
            Operation = ForeignMinisterOperation.Restore(Reports, Contact, state => ForeignContactOperation.Restore(
                F.Permissions, F.Contact.F.Service, c => new((ulong)c), Intelligence, state), decoded);
            Equal(decoded, Operation.Capture());
            if (Step?.Interaction is { } prompt)
            { Resume(); Equal(prompt, Step!.Interaction); Equal(CommandStatus.AwaitingInteraction, Step.Status); }
            Sequence(before, NativeWorldCodec.Encode(F.World, F.Data.Process)); Equal(random, F.Contact.F.T.T.Random.Capture());
            return decoded;
        }
        public void Dispose() => Operation.Dispose();
    }
    private static void ForeignMinisterCheckpointNavigation()
    {
        using var f = new ForeignCheckpointFixture(); f.Replace(); f.Resume(); f.Replace();
        foreach (int choice in new[] { 2, 3, 101, 0, 0, 0, 10, -2, 10, 6, 2 })
        { f.Resume(choice); Equal(CommandStatus.AwaitingInteraction, f.Step!.Status); f.Replace(); }
        Equal((byte)82, f.F.World.Civilizations[1].Attitude[2]);
        // Replacing report navigation must not reappraise even after live values change.
        f.F.World.Civilizations[2].AggressionCounter[1] = 19;
        f.Replace(); Equal((byte)19, f.F.World.Civilizations[2].AggressionCounter[1]);
        f.Resume(0); f.F.World.Globals.CivsAlive = CivilizationSet.Only(1);
        f.Resume(2); f.Replace(); // Unavailable intelligence retains its explanation.
        f.Resume(0); f.Resume(10); f.Replace(); // A vanished attitude target has no embassy window.
        f.Resume(0); f.Resume(0); Equal(0, f.Replace().Foreign!.Contacts.Count);
        f.Resume(-1); Equal(CommandStatus.Completed, f.Step!.Status); Equal(false, f.Operation.CanCapture);
        Throws<InvalidOperationException>(() => f.Operation.Capture());
    }
    private static void ForeignMinisterCheckpointVeto()
    {
        using var f = new ForeignCheckpointFixture(); var w = f.F.World; w.Events.Loaded = true;
        var entry = NegotiationEvent(w); entry.Values.Actions = new() { ChangeMoney = true, Text = true, JustOnce = true };
        entry.Values.MoneyReceiverCiv = 1; entry.Values.MoneyAmount = 11; entry.SetString(Event.TextBegin, new("Retained veto\0\ud800"));
        f.Resume(); w.Civilizations[1].Treaties[2].Contact = w.Civilizations[2].Treaties[1].Contact = false;
        f.Resume(18); Equal(211, w.Civilizations[1].Gold);
        var saved = f.Replace(); Equal(false, saved.Meeting!.Permission!.SelectedPermission);
        var live = w.Events.Collection.Find(entry.Identity)!; live.Values.DenyNegotiation = false;
        f.Resume(0); Equal("Scenario rules prohibit this negotiation.", f.Step!.Interaction!.Prompt);
        var denied = f.Replace();
        Throws<ArgumentException>(() => ForeignContactOperation.Restore(f.F.Permissions, f.F.Contact.F.Service,
            c => new((ulong)c + 10), _ => throw new InvalidOperationException("No intelligence during veto restore"), denied.Meeting!));
        f.Resume(0); Equal(CommandStatus.Completed, f.Step!.Status); Equal(211, w.Civilizations[1].Gold);
        Equal(true, live.Values.Actions.Consumed); Equal(false, w.Civilizations[1].Treaties[2].Contact);
        var permissionBytes = NativeContactStateCodec.Encode(saved.Meeting.Permission);
        Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeAudience(permissionBytes));
    }
    private static void ForeignMinisterCheckpointAudience()
    {
        using var f = new ForeignCheckpointFixture(audience: true);
        f.Resume(); f.Resume(18);
        for (int i = 0; i < 100 && !f.Step!.Interaction!.Prompt.StartsWith("Speak with"); ++i)
        { f.Replace(); f.Resume(f.Step.Interaction.Choices.Contains(0) ? 0 : f.Step.Interaction.Choices[0]); }
        Equal(true, f.Step!.Interaction!.Prompt.StartsWith("Speak with")); f.Replace();
        f.Resume(8); f.Replace(); f.Resume(2); f.Replace();
        int amount = f.Step!.Interaction!.Choices.First(c => c > 0);
        int before = f.F.World.Civilizations[1].Gold;
        f.Resume(amount); f.Replace(); Equal(before - amount, f.F.World.Civilizations[1].Gold);
        f.Resume(0); Equal(CommandStatus.Completed, f.Step!.Status); Equal(false, f.F.World.Diplomacy.AiMeetingActive);
        f.F.Consumed();
    }
    private static void ForeignMinisterCheckpointAdmission()
    {
        using var f = new ForeignCheckpointFixture(); f.Resume(); var saved = f.Operation.Capture();
        void Reject(ForeignMinisterOperationState state) => Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.EncodeForeignMinister(state));
        Reject(saved with { View = (ForeignMinisterView)255 });
        Reject(saved with { Target = 2 }); Reject(saved with { Preparation = 0 });
        Reject(saved with { Foreign = saved.Foreign! with { Contacts = null! } });
        Reject(saved with { Chooser = saved.Chooser! with { Recipient = default(ParticipantId) } });
        Reject(saved with { Foreign = saved.Foreign! with { Contacts = new([saved.Foreign.Contacts[0], saved.Foreign.Contacts[0]]) } });
        var bytes = NativeScenarioOwnerStateCodec.EncodeForeignMinister(saved);
        var bad = bytes.ToArray(); bad[^1] ^= 1; Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.DecodeForeignMinister(bad));
        bad = bytes[..^1]; Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.DecodeForeignMinister(bad));
        bad = bytes.ToArray(); bad[8] = 255; SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
        Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.DecodeForeignMinister(bad));
        f.Resume(2); f.Resume(3); f.Resume(101); saved = f.Operation.Capture();
        Reject(saved with { Prompt = saved.Prompt! with { Target = new EncyclopediaSubject(EncyclopediaSubjectKind.Advance, 98).Target() } });
        Reject(saved with { Embassy = saved.Embassy! with { Actor = 2 } });
        Reject(saved with { AdvancesPrompt = null });
        Reject(saved with { Prompt = saved.Prompt! with { Prompt = new string('x', NativeScenarioOwnerStateCodec.MaximumTextUnits + 1) } });
    }
    private static void ForeignMinisterCheckpointAudienceEntry()
    {
        foreach (bool failedPresentation in new[] { false, true })
        {
            using var f = new ForeignCheckpointFixture(); var w = f.F.World; w.Events.Loaded = true;
            var entry = NegotiationEvent(w, deny: false);
            entry.Values.Actions = new() { ChangeMoney = true, Text = true, ChangeTerrain = failedPresentation };
            entry.Values.MoneyReceiverCiv = 1; entry.Values.MoneyAmount = 7; entry.SetString(Event.TextBegin, new("entry"));
            if (failedPresentation)
            {
                for (int owner = 0; owner < 8; ++owner) f.F.Data.AddCity(100 + owner, owner, new(32, 2 + 2 * owner));
                entry.Values.TerrainRectangle[0] = entry.Values.TerrainRectangle[1] = entry.Values.TerrainRectangle[3] = new(38, 22);
                entry.Values.TerrainType = 1; f.F.FailTile = true;
            }
            f.Resume(); f.Resume(18); var saved = f.Replace();
            Equal(true, saved.Meeting!.Permission!.SelectedPermission);
            w.Events.Collection.Find(entry.Identity)!.Values.DenyNegotiation = true;
            f.Resume(0); saved = f.Replace();
            Equal(failedPresentation, saved.Meeting!.PermissionFailed);
            Equal(false, saved.Meeting.Audience!.Audience.Permission!.SelectedPermission);
            Equal(214, w.Civilizations[1].Gold);
            f.Resume(0); Equal(failedPresentation ? CommandStatus.Failed : CommandStatus.Completed, f.Step!.Status);
            Equal(214, w.Civilizations[1].Gold); Equal(false, w.Diplomacy.AiMeetingActive);
        }
    }
}
