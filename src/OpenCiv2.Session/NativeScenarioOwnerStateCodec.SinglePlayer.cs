using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// OC2ONE01 reuses frozen owner value encodings without inventing scenario authority.
public static partial class NativeScenarioOwnerStateCodec
{
    internal static void ValidateSinglePlayer(NativeSinglePlayerOwnerState saved)
    {
        var bundle = saved.Gameplay.Load();
        SinglePlayerRules.Validate(bundle, bundle.Values);
        foreach (var identity in new[] { saved.InitialRules, saved.LiveRules })
        {
            _ = GameRuleIdentityContent.Encode(identity);
            Require(identity.BundleId == bundle.Id && identity.Revision == bundle.Revision && identity.CustomMode == bundle.CustomMode
                && identity.GameplaySha256 == bundle.SemanticSha256 && identity.BehaviorSha256 == bundle.BehaviorSha256
                && (bundle.Hooks.Count != 0) == (identity.HookBindingsSha256 is not null)
                && (bundle.Calculations.Count != 0) == (identity.CalculationBindingsSha256 is not null), "single-player gameplay identity mismatch");
        }
        ValidateOwner(new(saved.Owner, saved.Files, saved.Input, saved.RoundCommand, OwnedList<byte>.Empty,
            OwnedList<ScenarioAuthorization>.Empty, saved.Call, ExactFrontendCursor: true));
    }

    internal static byte[] EncodeSinglePlayerMetadata(NativeSinglePlayerOwnerState saved)
    {
        var output = new ByteWriter();
        Write(output, saved.Owner);
        Write(output, saved.Files);
        Write(output, saved.Input);
        if (saved.RoundCommand?.Round.Entry?.Global is not null)
        { WriteThroneRound(output, saved.RoundCommand); }
        else if (saved.RoundCommand?.Round.Notices is not null)
        { WriteNoticeRound(output, saved.RoundCommand); }
        else
        { Write(output, saved.RoundCommand); }
        WritePlayers(output, saved.Owner);
        Write(output, saved.InitialRules);
        Write(output, saved.LiveRules);
        Write(output, saved.Preferences);
        Write(output, saved.Call);
        if (saved.RoundCommand?.Round.Notices is not null || saved.RoundCommand?.Round.Entry?.Global is not null)
        { WriteHolds(output, saved.Owner.RateHolds); }
        else if (saved.Owner.ArrivalMove is not null)
        { WriteArrivalMoveExtension(output, saved.Owner); }
        else if (saved.Owner.Council is not null)
        { WriteCouncilExtension(output, saved.Owner); }
        else if (saved.Owner.Foreign is not null)
        { WriteForeignExtension(output, saved.Owner); }
        else if (saved.Owner.Destruction is not null)
        { WriteDestructionExtension(output, saved.Owner); }
        else if (saved.Owner.UnitCreation is not null)
        { WriteUnitCreationExtension(output, saved.Owner); }
        else if (saved.Owner.RateEdit is not null)
        { WriteRateEditExtension(output, saved.Owner); }
        else if (HasGovernmentState(saved.Owner))
        { WriteGovernmentExtension(output, saved.Owner); }
        else
        {
            if (saved.Owner.Technology is { } technology)
            { WriteTechnologyCommand(output, technology); }
            if (saved.Owner.ResearchChoice is { } research)
            { WriteResearchChoiceCommand(output, research); }
            if (saved.Owner.ResearchCompletion is { } completion)
            { WriteResearchCompletionCommand(output, completion); }
        }
        Budget(output);
        return output.ToArray();
    }

    internal static NativeSinglePlayerOwnerState DecodeSinglePlayerMetadata(ReadOnlySpan<byte> bytes,
        OwnedList<byte> world, OwnedList<byte> gameplay, OwnedList<byte> presentation, GameplayArchive archive, bool technology = false, bool research = false, bool completion = false, bool government = false, bool rates = false, bool unitCreation = false, bool destruction = false, bool foreign = false, bool council = false, bool notices = false, bool throne = false, bool arrivalMove = false, bool captureMove = false)
    {
        var input = new ByteReader(bytes);
        var owner = Required(ReadSinglePlayerOwnerState(ref input));
        var files = Required(ReadClassicFileSnapshot(ref input));
        var human = ReadSinglePlayerInputState(ref input);
        var round = throne ? ReadThroneRound(ref input) : notices ? Required(ReadNoticeRound(ref input)) : ReadPendingRoundCommand(ref input);
        owner = ReadPlayers(ref input, owner, allowEmpty: true);
        var initial = Required(ReadGameRuleIdentity(ref input));
        var live = Required(ReadGameRuleIdentity(ref input));
        var preferences = ReadPreferenceSnapshot(ref input);
        string call = Required(ReadString(ref input));
        if (notices || throne)
        { owner = owner with { RateHolds = ReadHolds(ref input) }; }
        if (arrivalMove || captureMove)
        { owner = ReadArrivalMoveExtension(ref input, owner, captureMove); }
        if (council)
        { owner = ReadCouncilExtension(ref input, owner); }
        if (foreign)
        { owner = ReadForeignExtension(ref input, owner); }
        if (destruction)
        { owner = ReadDestructionExtension(ref input, owner); }
        if (unitCreation)
        { owner = ReadUnitCreationExtension(ref input, owner); }
        if (rates)
        { owner = ReadRateEditExtension(ref input, owner); }
        if (government)
        { owner = ReadGovernmentExtension(ref input, owner); }
        if (technology)
        { owner = owner with { Technology = ReadTechnologyCommand(ref input) }; }
        if (research)
        { owner = owner with { ResearchChoice = ReadResearchChoiceCommand(ref input) }; }
        if (completion)
        { owner = owner with { ResearchCompletion = ReadResearchCompletionCommand(ref input) }; }
        Require(input.Remaining.IsEmpty, "trailing single-player metadata bytes");
        return new(world, gameplay, presentation, archive, owner, files, human, round, initial, live, preferences, call);
    }
}
