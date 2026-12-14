using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

/// <summary>Native full-session replay formats 1–41. Hashes detect damage and bind inputs;
/// they do not authenticate a recording or grant access to files, controllers or commands.</summary>
public static partial class SinglePlayerReplayCodec
{
    public const int MaximumFrames = 65536;
    public const int MaximumAdvanceSteps = 16 * 1024 * 1024;
    public const int MaximumText = 65536;
    public const int MaximumManifestBytes = 4 * 1024 * 1024;
    public const int MaximumTapeBytes = 64 * 1024 * 1024;
    public const int MaximumBytes = MaximumManifestBytes + MaximumTapeBytes + 49;
    private static ReadOnlySpan<byte> Magic => "OC2REPLY"u8;

    private static bool IsHotseatInput(SinglePlayerReplayInput input) => input is SinglePlayerReplayInput.HotseatAdvance
        or SinglePlayerReplayInput.HotseatAccess or SinglePlayerReplayInput.HotseatHandoff or SinglePlayerReplayInput.HotseatRetire or SinglePlayerReplayInput.HotseatUpdates or SinglePlayerReplayInput.HotseatTimerCallback or SinglePlayerReplayInput.HotseatTimerControl;

    public static string InitializationSha256(SinglePlayerReplayInitialization initialization) =>
        Convert.ToHexStringLower(SHA256.HashData(ManifestBytes(initialization)));

    public static byte[] Encode(SinglePlayerReplayDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        byte[] manifest = ManifestBytes(document.Initialization);
        if (document.Tape.InitializationSha256 != Convert.ToHexStringLower(SHA256.HashData(manifest)))
        {
            throw new ArgumentException("Replay initialization identity does not match.");
        }

        bool hotseat = document.Initialization.Profile == "native-hotseat-owner/1";
        if (!hotseat && document.Tape.Frames.Any(f => IsHotseatInput(f.Input)))
        { throw new ArgumentException("Hotseat inputs require the hotseat owner profile"); }
        bool scenarios = document.Tape.Initial.ScenarioSha256 is not null;
        if (hotseat && !scenarios)
        { throw new ArgumentException("Hotseat replay requires its owner audit"); }
        bool menuDeletion = document.Tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.DestructionEditor { Edit.Refocus: true });
        if (hotseat && menuDeletion)
        { throw new ArgumentException("Stack editing requires a single-player editor owner"); }
        bool assetFallbacks = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.RuleAssetExport { Output.Reads.Count: > 2 });
        if (hotseat && assetFallbacks)
        { throw new ArgumentException("Asset exports require a single-player editor owner"); }
        bool connectedTerrain = document.Tape.Frames.Any(frame => frame.Input is
            SinglePlayerReplayInput.RuleAssetImport { ConnectedTerrain: true } or
            SinglePlayerReplayInput.RuleAssetExport { ConnectedTerrain: true } or
            SinglePlayerReplayInput.PixelAsset { ConnectedTerrain: true });
        if (hotseat && connectedTerrain)
        { throw new ArgumentException("Asset edits require a single-player editor owner"); }
        bool sampledKeys = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.PixelAsset { SampledKey: true });
        bool pixelAssets = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.PixelAsset);
        if (hotseat && pixelAssets)
        { throw new ArgumentException("Pixel edits require a single-player editor owner"); }
        bool mapExports = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.Save { MapExport: true });
        if (hotseat && mapExports)
        { throw new ArgumentException("Map exports require a single-player editor owner"); }
        bool assetExports = pixelAssets || mapExports || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.RuleAssetExport);
        bool cityAssets = assetExports || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.RuleAssetImport { Edit.Request.Parent: RuleAssetParent.City });
        bool ruleAssets = assetExports || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.RuleAssetImport);
        bool unitAssets = ruleAssets || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.UnitAssetImport);
        bool unitSounds = unitAssets || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.UnitSound);
        bool cosmicRules = unitSounds || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.CosmicRules);
        bool tribeRules = cosmicRules || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.TribeRules);
        bool terrainRules = tribeRules || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.TerrainRules);
        bool unitEditors = terrainRules || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.UnitRules);
        bool improvementEditors = unitEditors || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.ImprovementRules);
        bool ruleEditors = improvementEditors || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.AdvanceRules);
        bool eventEditors = ruleEditors || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.EventEditor);
        bool controls = eventEditors || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.ControlEditor);
        bool destruction = controls || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.DestructionEditor);
        bool unitCreation = destruction || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.UnitCreationEditor);
        bool terrainEditor = unitCreation || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.TerrainEditor);
        bool scenarioMode = terrainEditor || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.ScenarioMode);
        bool scenarioExport = scenarioMode || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.Save { ScenarioExport: true });
        bool scenarioEditor = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.ScenarioEditor);
        bool governmentSelection = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.GovernmentSelectionEditor);
        bool researchCompletion = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.ResearchCompletionEditor);
        bool researchChoice = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.ResearchChoiceEditor);
        bool technology = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.TechnologyEditor);
        bool names = scenarioExport || scenarioEditor || governmentSelection || researchCompletion || researchChoice || technology || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.CivilizationEditor e
            && (e.Edit.Names is not null || e.Edit.Kind is CivilizationWorldEditKind.PrepareNames or CivilizationWorldEditKind.Names));
        bool civilizations = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.CivilizationEditor);
        bool editors = scenarioExport || scenarioEditor || governmentSelection || researchCompletion || researchChoice || technology || civilizations || document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.Editor);
        bool runs = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.AdvanceRun);
        bool rules = document.Tape.RulesSha256 is not null;
        bool continuations = document.Tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.Save { RuleContinuation: true });
        if ((continuations || scenarios || editors) && !rules)
        {
            throw new ArgumentException("Continuation replay requires effective rule identity");
        }

        bool views = rules || runs || document.Tape.Frames.Any(frame => frame.View is not null);
        var tape = new Writer(MaximumTapeBytes);
        WriteTape(tape, document.Tape, views, continuations || scenarios || editors, scenarios, names, scenarioExport, mapExports || pixelAssets || assetFallbacks || connectedTerrain || menuDeletion, assetFallbacks);
        var output = new Writer(MaximumBytes);
        output.Raw(Magic);
        // Version 41 extends the host view independently of the underlying
        // input profile (including the two hotseat-only formats).
        if (document.Tape.Frames.Any(f => f.View?.CityOpen == true))
        { output.U32(41); }
        output.U32(menuDeletion ? 40u : connectedTerrain ? 39u : sampledKeys ? 38u : assetFallbacks ? 37u : pixelAssets ? 36u : mapExports ? 35u : document.Tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.HotseatTimerCallback or SinglePlayerReplayInput.HotseatTimerControl) ? 34u : hotseat ? 33u : assetExports ? 32u : cityAssets ? 31u : ruleAssets ? 30u : unitAssets ? 29u : unitSounds ? 28u : cosmicRules ? 27u : tribeRules ? 26u : terrainRules ? 25u : unitEditors ? 24u : improvementEditors ? 23u : ruleEditors ? 22u : eventEditors ? 21u : controls ? 20u : destruction ? 19u : unitCreation ? 18u : terrainEditor ? 17u : scenarioMode ? 16u : scenarioExport ? 15u : scenarioEditor ? 14u : governmentSelection ? 13u : researchCompletion ? 12u : researchChoice ? 11u : technology ? 10u : names ? 9u : civilizations ? 8u : editors ? 7u : scenarios ? 6u : continuations ? 5u : rules ? 4u : runs ? 3u : views ? 2u : 1u);
        if (editors || hotseat)
        {
            output.Bool(scenarios);
        }
        output.I32(manifest.Length);
        output.Raw(manifest);
        output.Raw(tape.Bytes());
        output.Raw(SHA256.HashData(output.Bytes()));
        return output.Bytes();
    }

    public static SinglePlayerReplayDocument Decode(ReadOnlySpan<byte> encoded)
    {
        try
        { return DecodeCore(encoded); }
        catch (DecodeException error) { throw new ArgumentException("Truncated full-session replay.", error); }
    }

    private static SinglePlayerReplayDocument DecodeCore(ReadOnlySpan<byte> encoded)
    {
        if (encoded.Length is < 48 or > MaximumBytes)
        {
            throw new ArgumentException("Replay document length is invalid.");
        }

        var payload = encoded[..^32];
        if (!SHA256.HashData(payload).AsSpan().SequenceEqual(encoded[^32..]))
        {
            throw new ArgumentException("Replay integrity failure.");
        }

        var reader = new Reader(payload);
        bool magic = reader.Raw(8).SequenceEqual(Magic);
        uint version = reader.U32();
        bool cityWindows = version == 41;
        if (cityWindows)
        { version = reader.U32(); }
        if (!magic || version is not (1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 11 or 12 or 13 or 14 or 15 or 16 or 17 or 18 or 19 or 20 or 21 or 22 or 23 or 24 or 25 or 26 or 27 or 28 or 29 or 30 or 31 or 32 or 33 or 34 or 35 or 36 or 37 or 38 or 39 or 40))
        {
            throw new ArgumentException("Unsupported full-session replay format.");
        }

        bool scenarios = version >= 7 ? reader.Bool() : version == 6;
        int length = reader.Count(MaximumManifestBytes);
        var manifest = reader.Raw(length);
        var manifestReader = new Reader(manifest);
        var initialization = ReadManifest(ref manifestReader);
        manifestReader.End();
        // Strict canonical ordering ensures one identity for a logical manifest.
        if (!ManifestBytes(initialization).AsSpan().SequenceEqual(manifest))
        {
            throw new ArgumentException("Noncanonical replay initialization.");
        }

        if (reader.Remaining > MaximumTapeBytes)
        {
            throw new ArgumentException("Replay tape exceeds limit.");
        }

        var tape = ReadTape(ref reader, version >= 2, version >= 3, version >= 4, version >= 5, scenarios, version >= 7, version >= 8, version >= 9, version >= 10, version >= 11, version >= 12, version >= 13, version >= 14, version >= 15, version >= 16, version >= 17, version >= 18, version >= 19, version >= 20, version >= 21, version >= 22, version >= 23, version >= 24, version >= 25, version >= 26, version >= 27, version >= 28, version >= 29, version >= 30, version >= 31, version >= 32, version is 33 or 34, version == 34, version >= 35, version >= 36, version >= 37, version >= 38, version >= 39, version >= 40, cityWindows);
        if (cityWindows && !tape.Frames.Any(f => f.View?.CityOpen == true))
        { throw new ArgumentException("Missing open city window in extended replay."); }
        reader.End();
        if ((version is 33 or 34) != (initialization.Profile == "native-hotseat-owner/1"))
        { throw new ArgumentException("Replay owner profile does not match its wire version"); }
        if (tape.InitializationSha256 != Convert.ToHexStringLower(SHA256.HashData(manifest)))
        {
            throw new ArgumentException("Replay initialization identity does not match.");
        }

        return new(initialization, tape);
    }

    private static byte[] ManifestBytes(SinglePlayerReplayInitialization value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var writer = new Writer(MaximumManifestBytes);
        string profile = Name(value.Profile);
        int slash = profile.LastIndexOf('/');
        if (slash < 1 || slash == profile.Length - 1 || profile[slash + 1] is < '1' or > '9' ||
            profile[(slash + 1)..].Any(c => c is < '0' or > '9'))
        {
            throw new ArgumentException("Replay profile needs a positive decimal version suffix.");
        }

        writer.Text(profile);
        writer.Hash(value.EngineSha256);
        writer.Count(value.Files.Count, 256);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in value.Files.OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            if (!names.Add(Name(file.Name)) || file.Length < 0)
            {
                throw new ArgumentException("Invalid replay resource identity.");
            }

            writer.Text(file.Name);
            writer.U64((ulong)file.Length);
            writer.Hash(file.Sha256);
        }
        names.Clear();
        writer.Count(value.Parameters.Count, 256);
        foreach (var parameter in value.Parameters.OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            if (!names.Add(Name(parameter.Name)) || parameter.Value is not
                (CommandValue.Integer or CommandValue.Boolean or CommandValue.Text))
            {
                throw new ArgumentException("Invalid replay initialization parameter.");
            }

            WriteValue(writer, parameter);
        }
        return writer.Bytes();
    }

    private static string Name(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 256 || value.Any(c =>
            c is not (>= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '.' or '_' or '-' or '/')))
        {
            throw new ArgumentException("Invalid replay identity name.");
        }

        return value;
    }

    private static SinglePlayerReplayInitialization ReadManifest(ref Reader reader)
    {
        string profile = reader.Text(), engine = reader.Hash();
        var files = new ReplayFileIdentity[reader.Count(256)];
        for (int i = 0; i < files.Length; ++i)
        {
            string name = reader.Text();
            ulong length = reader.U64();
            if (length > long.MaxValue)
            {
                throw new ArgumentException("Invalid replay resource length.");
            }

            files[i] = new(name, (long)length, reader.Hash());
        }
        var parameters = new NamedValue[reader.Count(256)];
        for (int i = 0; i < parameters.Length; ++i)
        {
            parameters[i] = ReadValue(ref reader);
        }

        return new(profile, engine, new(files), new(parameters));
    }

    private static void WriteTape(Writer writer, SinglePlayerReplayTape tape, bool views, bool continuations, bool scenarios, bool names, bool scenarioExport, bool mapExports, bool assetFallbacks)
    {
        writer.Hash(tape.InitializationSha256);
        writer.Hash(tape.ScriptSha256);
        if (tape.RulesSha256 is { } rules)
        { writer.Hash(rules); }
        WriteBoundary(writer, tape.Initial, scenarios);
        writer.Count(tape.Frames.Count, MaximumFrames);
        var budget = new FrameBudget();
        foreach (var frame in tape.Frames)
        {
            budget.Spend(frame.Input);
            if (views)
            {
                WriteView(writer, frame.View);
            }

            switch (frame.Input)
            {
                case SinglePlayerReplayInput.HotseatTimerControl timerControl:
                    writer.U8(39);
                    writer.Bool(timerControl.Resume);
                    break;
                case SinglePlayerReplayInput.HotseatTimerCallback timer:
                    writer.U8(38);
                    writer.Id(timer.Registration);
                    break;
                case SinglePlayerReplayInput.HotseatUpdates updates:
                    writer.U8(37);
                    writer.Id(updates.Controller.Value);
                    break;
                case SinglePlayerReplayInput.HotseatAdvance advance:
                    writer.U8(33);
                    writer.Bool(advance.Changed);
                    break;
                case SinglePlayerReplayInput.HotseatAccess access:
                    writer.U8(34);
                    writer.Bool(access.Accepted);
                    writer.Bool(access.PasswordSupplied);
                    writer.Bool(access.Granted);
                    break;
                case SinglePlayerReplayInput.HotseatHandoff handoff:
                    writer.U8(35);
                    writer.Bool(handoff.Accepted);
                    writer.Bool(handoff.PasswordSupplied);
                    break;
                case SinglePlayerReplayInput.HotseatRetire retire:
                    writer.U8(36);
                    writer.Id(retire.Id.Value);
                    writer.Bool(retire.Retired);
                    break;
                case SinglePlayerReplayInput.Command command:
                    writer.U8(0);
                    writer.Bool(command.Controller.HasValue);
                    if (command.Controller is { } controller)
                    {
                        writer.Id(controller.Value);
                    }

                    bool playerInput = command.Step is LocalReplayStep.Submit or LocalReplayStep.Reply or LocalReplayStep.TextReply or LocalReplayStep.Cancel;
                    if (playerInput != command.Controller.HasValue)
                    {
                        throw new ArgumentException("Invalid replay controller context.");
                    }

                    WriteStep(writer, command.Step);
                    break;
                case SinglePlayerReplayInput.Bind bind:
                    writer.U8(1);
                    writer.Id(bind.Controller.Value);
                    writer.Enum(bind.Kind);
                    break;
                case SinglePlayerReplayInput.Revoke revoke:
                    writer.U8(2);
                    writer.Id(revoke.Controller.Value);
                    break;
                case SinglePlayerReplayInput.Save save:
                    writer.U8(3);
                    if (continuations)
                    {
                        writer.Bool(save.RuleContinuation);
                    }

                    if (save.ScenarioExport && save.RuleContinuation || save.MapExport && (save.ScenarioExport || save.RuleContinuation))
                    { throw new ArgumentException("Map export, scenario export and rule continuation are mutually exclusive"); }
                    if (scenarioExport)
                    {
                        writer.Bool(save.ScenarioExport);
                    }

                    if (mapExports)
                    { writer.Bool(save.MapExport); }
                    writer.Text(save.Path);
                    writer.Enum(save.Status);
                    writer.Bool(save.AttemptedSha256 is not null);
                    if (save.AttemptedSha256 is { } hash)
                    {
                        writer.Hash(hash);
                    }

                    break;
                case SinglePlayerReplayInput.Stop:
                    writer.U8(4);
                    break;
                case SinglePlayerReplayInput.TerrainEditor terrain:
                    writer.U8(18);
                    writer.I32((int)terrain.Edit.Kind);
                    writer.U64(terrain.Edit.Revision);
                    writer.I32(terrain.Edit.Position.X);
                    writer.I32(terrain.Edit.Position.Y);
                    writer.Bool(terrain.Edit.ChainTerrain is not null);
                    if (terrain.Edit.ChainTerrain is { } chain)
                    {
                        writer.I32(chain);
                    }

                    writer.I32(terrain.Edit.Value);
                    WriteReceipt(writer, terrain.Receipt);
                    writer.Hash(terrain.WorldSha256);
                    writer.Hash(terrain.FilesSha256);
                    break;
                case SinglePlayerReplayInput.ScenarioMode mode:
                    writer.U8(17);
                    writer.I32((int)mode.Edit.Kind);
                    writer.U64(mode.Edit.Revision);
                    writer.Bool(mode.Edit.Confirm);
                    writer.Bool(mode.Edit.Folder is not null);
                    if (mode.Edit.Folder is { } folder)
                    {
                        writer.Text(folder);
                    }

                    WriteReceipt(writer, mode.Result.Receipt);
                    writer.Bool(mode.Result.FolderRequired);
                    WriteModeOutput(writer, mode.Output);
                    writer.Hash(mode.WorldSha256);
                    writer.Hash(mode.FilesSha256);
                    break;
                case SinglePlayerReplayInput.ScenarioEditor edit:
                    writer.U8(16);
                    writer.I32((int)edit.Edit.Kind);
                    writer.U64(edit.Edit.Revision);
                    writer.I32(edit.Edit.Value);
                    writer.Bool(edit.Edit.Text is not null);
                    if (edit.Edit.Text is { } text)
                    {
                        writer.Text(text);
                    }

                    WriteReceipt(writer, edit.Receipt);
                    writer.Hash(edit.WorldSha256);
                    break;
                case SinglePlayerReplayInput.CivilizationEditor edit:
                    writer.U8(11);
                    WriteCivilizationEdit(writer, edit.Edit, names);
                    WriteReceipt(writer, edit.Receipt);
                    writer.Hash(edit.WorldSha256);
                    writer.Hash(edit.ProcessSha256);
                    break;
                case SinglePlayerReplayInput.GovernmentSelectionEditor edit:
                    writer.U8(15);
                    writer.U64(edit.Edit.Revision);
                    writer.U8(edit.Edit.Civilization.Value);
                    writer.Id(edit.Id.Value);
                    writer.Enum(edit.Status);
                    writer.Text(edit.Code);
                    break;
                case SinglePlayerReplayInput.ResearchCompletionEditor edit:
                    writer.U8(14);
                    writer.U64(edit.Edit.Revision);
                    writer.U8(edit.Edit.Civilization.Value);
                    writer.Id(edit.Id.Value);
                    writer.Enum(edit.Status);
                    writer.Text(edit.Code);
                    break;
                case SinglePlayerReplayInput.ResearchChoiceEditor edit:
                    writer.U8(13);
                    writer.U64(edit.Edit.Revision);
                    writer.U8(edit.Edit.Civilization.Value);
                    writer.Id(edit.Id.Value);
                    writer.Enum(edit.Status);
                    writer.Text(edit.Code);
                    break;
                case SinglePlayerReplayInput.PixelAsset edit:
                    writer.U8(edit.ConnectedTerrain ? (edit.SampledKey ? (byte)44 : (byte)45) : (edit.SampledKey ? (byte)41 : (byte)40));
                    WritePixelAsset(writer, edit);
                    break;
                case SinglePlayerReplayInput.RuleAssetExport edit:
                    writer.U8(edit.ConnectedTerrain ? (byte)43 : (byte)32);
                    WriteRuleAssetExport(writer, edit, assetFallbacks ? 4 : 2);
                    break;
                case SinglePlayerReplayInput.RuleAssetImport edit:
                    writer.U8(edit.ConnectedTerrain ? (byte)42 : (byte)31);
                    WriteRuleAsset(writer, edit);
                    break;
                case SinglePlayerReplayInput.UnitAssetImport edit:
                    writer.U8(30);
                    WriteUnitAsset(writer, edit);
                    break;
                case SinglePlayerReplayInput.UnitSound edit:
                    writer.U8(29);
                    WriteUnitSound(writer, edit);
                    break;
                case SinglePlayerReplayInput.CosmicRules edit:
                    writer.U8(28);
                    WriteCosmicRules(writer, edit);
                    break;
                case SinglePlayerReplayInput.TribeRules edit:
                    writer.U8(27);
                    WriteTribeRules(writer, edit);
                    break;
                case SinglePlayerReplayInput.TerrainRules edit:
                    writer.U8(26);
                    WriteTerrainRules(writer, edit);
                    break;
                case SinglePlayerReplayInput.UnitRules edit:
                    writer.U8(25);
                    WriteUnitRules(writer, edit);
                    break;
                case SinglePlayerReplayInput.ImprovementRules edit:
                    writer.U8(24);
                    WriteImprovementRules(writer, edit);
                    break;
                case SinglePlayerReplayInput.AdvanceRules edit:
                    writer.U8(23);
                    WriteAdvanceRules(writer, edit);
                    break;
                case SinglePlayerReplayInput.EventEditor edit:
                    writer.U8(22);
                    WriteEventEditor(writer, edit);
                    break;
                case SinglePlayerReplayInput.ControlEditor edit:
                    writer.U8(21);
                    writer.I32((int)edit.Edit.Kind);
                    writer.U64(edit.Edit.Revision);
                    writer.Bool(edit.Edit.Civilization is not null);
                    if (edit.Edit.Civilization is { } selected)
                    { writer.U8(selected.Value); }
                    WriteReceipt(writer, edit.Receipt);
                    writer.Hash(edit.WorldSha256);
                    break;
                case SinglePlayerReplayInput.DestructionEditor edit:
                    writer.U8(edit.Edit.Refocus ? (byte)46 : (byte)20);
                    writer.U64(edit.Edit.Revision);
                    writer.Bool(edit.Edit.Position is not null);
                    if (edit.Edit.Position is { } point)
                    { writer.I32(point.X); writer.I32(point.Y); }
                    writer.Bool(edit.Edit.Civilization is not null);
                    if (edit.Edit.Civilization is { } owner)
                    { writer.U8(owner.Value); }
                    writer.Id(edit.Id.Value);
                    writer.Enum(edit.Status);
                    writer.Text(edit.Code);
                    break;
                case SinglePlayerReplayInput.UnitCreationEditor edit:
                    writer.U8(19);
                    writer.U64(edit.Edit.Revision);
                    writer.U8(edit.Edit.Owner.Value);
                    writer.I32(edit.Edit.Type);
                    writer.I32(edit.Edit.Position.X);
                    writer.I32(edit.Edit.Position.Y);
                    writer.Bool(edit.Edit.Veteran);
                    writer.Bool(edit.Edit.ShowObsolete);
                    writer.Bool(edit.Edit.IgnorePrerequisites);
                    writer.Id(edit.Id.Value);
                    writer.Enum(edit.Status);
                    writer.Text(edit.Code);
                    break;
                case SinglePlayerReplayInput.TechnologyEditor edit:
                    writer.U8(12);
                    writer.U64(edit.Edit.Revision);
                    writer.U8(edit.Edit.Civilization.Value);
                    writer.I32(edit.Edit.Advance);
                    writer.Bool(edit.Edit.All);
                    writer.Id(edit.Id.Value);
                    writer.Enum(edit.Status);
                    writer.Text(edit.Code);
                    break;
                case SinglePlayerReplayInput.Editor edit:
                    writer.U8(10);
                    WriteEdit(writer, edit.Edit);
                    WriteReceipt(writer, edit.Receipt);
                    writer.Hash(edit.WorldSha256);
                    break;
                case SinglePlayerReplayInput.AdvanceRun run:
                    writer.U8(5);
                    writer.I32(run.Count);
                    writer.Hash(run.AuditSha256);
                    break;
                default:
                    if (!scenarios || !WriteScenarioInput(writer, frame.Input))
                    { throw new ArgumentException("Unknown replay input."); }
                    break;
            }
            WriteBoundary(writer, frame.After, scenarios);
        }
    }

    private static SinglePlayerReplayTape ReadTape(ref Reader reader, bool views, bool runs, bool rules, bool continuations, bool scenarios, bool editors, bool civilizations, bool names, bool technology, bool researchChoice, bool researchCompletion, bool governmentSelection, bool scenarioEditor, bool scenarioExport, bool scenarioMode, bool terrainEditor, bool unitCreation, bool destruction, bool controls, bool eventEditors, bool ruleEditors, bool improvementEditors, bool unitEditors, bool terrainRules, bool tribeRules, bool cosmicRules, bool unitSounds, bool unitAssets, bool ruleAssets, bool cityAssets, bool assetExports, bool hotseat, bool timerCallbacks, bool mapExports, bool pixelAssets, bool assetFallbacks, bool sampledKeys, bool connectedTerrain, bool menuDeletion, bool cityWindows)
    {
        string initialization = reader.Hash(), script = reader.Hash();
        string? ruleIdentity = rules ? reader.Hash() : null;
        var initial = ReadBoundary(ref reader, scenarios);
        int count = reader.Count(MaximumFrames);
        // A frame includes its discriminant, boundary and optional-view presence byte.
        if (count > reader.Remaining / (scenarios ? 182 : views ? 150 : 149))
        {
            throw new ArgumentException("Truncated replay frames.");
        }

        var frames = new SinglePlayerReplayFrame[count];
        var budget = new FrameBudget();
        for (int i = 0; i < frames.Length; ++i)
        {
            var view = views ? ReadView(ref reader, cityWindows) : null;
            SinglePlayerReplayInput input;
            byte tag = reader.U8();
            switch (tag)
            {
                case 39 when timerCallbacks:
                    input = new SinglePlayerReplayInput.HotseatTimerControl(reader.Bool());
                    break;
                case 38 when timerCallbacks:
                    input = new SinglePlayerReplayInput.HotseatTimerCallback(reader.Id());
                    break;
                case 37 when hotseat:
                    input = new SinglePlayerReplayInput.HotseatUpdates(new(reader.Id()));
                    break;
                case 33 when hotseat:
                    input = new SinglePlayerReplayInput.HotseatAdvance(reader.Bool());
                    break;
                case 34 when hotseat:
                    input = new SinglePlayerReplayInput.HotseatAccess(reader.Bool(), reader.Bool(), reader.Bool());
                    break;
                case 35 when hotseat:
                    input = new SinglePlayerReplayInput.HotseatHandoff(reader.Bool(), reader.Bool());
                    break;
                case 36 when hotseat:
                    input = new SinglePlayerReplayInput.HotseatRetire(new(reader.Id()), reader.Bool());
                    break;
                case 0:
                    ControllerId? controller = reader.Bool() ? new(reader.Id()) : null;
                    var step = ReadStep(ref reader);
                    bool playerInput = step is LocalReplayStep.Submit or LocalReplayStep.Reply or LocalReplayStep.TextReply or LocalReplayStep.Cancel;
                    if (playerInput != controller.HasValue)
                    {
                        throw new ArgumentException("Invalid replay controller context.");
                    }

                    input = new SinglePlayerReplayInput.Command(controller, step);
                    break;
                case 1:
                    input = new SinglePlayerReplayInput.Bind(new(reader.Id()), reader.Enum<ControllerKind>());
                    break;
                case 2:
                    input = new SinglePlayerReplayInput.Revoke(new(reader.Id()));
                    break;
                case 3:
                    bool continuation = continuations && reader.Bool();
                    bool export = scenarioExport && reader.Bool();
                    bool mapExport = mapExports && reader.Bool();
                    if (continuation && export || mapExport && (continuation || export))
                    {
                        throw new ArgumentException("Map export, scenario export and rule continuation are mutually exclusive");
                    }

                    string path = reader.Text();
                    var status = reader.Enum<ReplaySaveStatus>();
                    input = new SinglePlayerReplayInput.Save(path, status, reader.Bool() ? reader.Hash() : null)
                    { RuleContinuation = continuation, ScenarioExport = export, MapExport = mapExport };
                    break;
                case 4:
                    input = new SinglePlayerReplayInput.Stop();
                    break;
                case 42 when connectedTerrain:
                    input = ReadRuleAsset(ref reader, true);
                    break;
                case 43 when connectedTerrain:
                    input = ReadRuleAssetExport(ref reader, 4, true);
                    break;
                case 44 when connectedTerrain:
                    input = ReadPixelAsset(ref reader, true, true);
                    break;
                case 45 when connectedTerrain:
                    input = ReadPixelAsset(ref reader, false, true);
                    break;
                case 40 when pixelAssets:
                    input = ReadPixelAsset(ref reader, false);
                    break;
                case 41 when sampledKeys:
                    input = ReadPixelAsset(ref reader, true);
                    break;
                case 32 when assetExports:
                    input = ReadRuleAssetExport(ref reader, assetFallbacks ? 4 : 2);
                    break;
                case 31 when ruleAssets:
                    input = ReadRuleAsset(ref reader);
                    if (!cityAssets && input is SinglePlayerReplayInput.RuleAssetImport { Edit.Request.Parent: RuleAssetParent.City })
                    { throw new ArgumentException("City asset import requires replay format 31"); }
                    break;
                case 30 when unitAssets:
                    input = ReadUnitAsset(ref reader);
                    break;
                case 29 when unitSounds:
                    input = ReadUnitSound(ref reader);
                    break;
                case 28 when cosmicRules:
                    input = ReadCosmicRules(ref reader);
                    break;
                case 27 when tribeRules:
                    input = ReadTribeRules(ref reader);
                    break;
                case 26 when terrainRules:
                    input = ReadTerrainRules(ref reader);
                    break;
                case 25 when unitEditors:
                    input = ReadUnitRules(ref reader);
                    break;
                case 24 when improvementEditors:
                    input = ReadImprovementRules(ref reader);
                    break;
                case 23 when ruleEditors:
                    input = ReadAdvanceRules(ref reader);
                    break;
                case 22 when eventEditors:
                    input = ReadEventEditor(ref reader);
                    break;
                case 21 when controls:
                    var controlKind = (ControlWorldEditKind)reader.I32();
                    ulong controlRevision = reader.U64();
                    CivilizationSlot? controlCivilization = reader.Bool() ? new(reader.U8()) : null;
                    input = new SinglePlayerReplayInput.ControlEditor(new(controlKind, controlRevision, controlCivilization),
                        ReadReceipt(ref reader), reader.Hash());
                    break;
                case 46 when menuDeletion:
                case 20 when destruction:
                    var destructionEdit = new DestructionWorldEdit(reader.U64(), reader.Bool() ? new(reader.I32(), reader.I32()) : null,
                        reader.Bool() ? new(reader.U8()) : null, tag == 46);
                    input = new SinglePlayerReplayInput.DestructionEditor(destructionEdit, new(reader.Id()), reader.Enum<CommandStatus>(), reader.Text());
                    break;
                case 19 when unitCreation:
                    input = new SinglePlayerReplayInput.UnitCreationEditor(new(reader.U64(), new(reader.U8()), reader.I32(),
                        new(reader.I32(), reader.I32()), reader.Bool(), reader.Bool(), reader.Bool()),
                        new(reader.Id()), reader.Enum<CommandStatus>(), reader.Text());
                    break;
                case 18 when terrainEditor:
                    var terrainEdit = new TerrainWorldEdit((TerrainWorldEditKind)reader.I32(), reader.U64(), new(reader.I32(), reader.I32()), reader.Bool() ? reader.I32() : null, reader.I32());
                    input = new SinglePlayerReplayInput.TerrainEditor(terrainEdit, ReadReceipt(ref reader), reader.Hash(), reader.Hash());
                    break;
                case 17 when scenarioMode:
                    var modeEdit = new ScenarioModeEdit((ScenarioModeEditKind)reader.I32(), reader.U64(), reader.Bool(), reader.Bool() ? reader.Text() : null);
                    var modeResult = new ScenarioModeResult(ReadReceipt(ref reader), reader.Bool());
                    input = new SinglePlayerReplayInput.ScenarioMode(modeEdit, modeResult, ReadModeOutput(ref reader), reader.Hash(), reader.Hash());
                    break;
                case 16 when scenarioEditor:
                    var kind = (ScenarioWorldEditKind)reader.I32();
                    ulong revision = reader.U64();
                    int value = reader.I32();
                    string? text = reader.Bool() ? reader.Text() : null;
                    input = new SinglePlayerReplayInput.ScenarioEditor(new(kind, revision, value, text), ReadReceipt(ref reader), reader.Hash());
                    break;
                case 15 when governmentSelection:
                    input = new SinglePlayerReplayInput.GovernmentSelectionEditor(new(reader.U64(), new(reader.U8())),
                        new(reader.Id()), reader.Enum<CommandStatus>(), reader.Text());
                    break;
                case 14 when researchCompletion:
                    input = new SinglePlayerReplayInput.ResearchCompletionEditor(new(reader.U64(), new(reader.U8())),
                        new(reader.Id()), reader.Enum<CommandStatus>(), reader.Text());
                    break;
                case 13 when researchChoice:
                    input = new SinglePlayerReplayInput.ResearchChoiceEditor(new(reader.U64(), new(reader.U8())),
                        new(reader.Id()), reader.Enum<CommandStatus>(), reader.Text());
                    break;
                case 12 when technology:
                    input = new SinglePlayerReplayInput.TechnologyEditor(new(reader.U64(), new(reader.U8()), reader.I32(), reader.Bool()),
                        new(reader.Id()), reader.Enum<CommandStatus>(), reader.Text());
                    break;
                case 11 when civilizations:
                    input = new SinglePlayerReplayInput.CivilizationEditor(ReadCivilizationEdit(ref reader, names), ReadReceipt(ref reader), reader.Hash(), reader.Hash());
                    break;
                case 10 when editors:
                    input = new SinglePlayerReplayInput.Editor(ReadEdit(ref reader), ReadReceipt(ref reader), reader.Hash());
                    break;
                case 5 when runs:
                    input = new SinglePlayerReplayInput.AdvanceRun(reader.I32(), reader.Hash());
                    break;
                default:
                    input = scenarios ? ReadScenarioInput(ref reader, tag) : throw new ArgumentException("Unknown replay input.");
                    break;
            }
            budget.Spend(input);
            frames[i] = new(input, ReadBoundary(ref reader, scenarios)) { View = view };
        }
        return new(initialization, script, initial, new(frames)) { RulesSha256 = ruleIdentity };
    }

    /// <summary>Version 3 advance-run hash chain. Each link includes the previous digest
    /// (or 32 zero bytes), exact pre-input view, original advance receipt and full boundary.</summary>
    public static string AdvanceAudit(string? previous, SinglePlayerReplayView? view,
        LocalReplayStep.Advance step, SinglePlayerReplayBoundary after)
    {
        var writer = new Writer(MaximumTapeBytes);
        writer.Raw(after.ScenarioSha256 is null ? "OC2ADV03"u8 : "OC2ADV06"u8);
        writer.Hash(previous ?? new string('0', 64));
        WriteView(writer, view);
        WriteStep(writer, step);
        WriteBoundary(writer, after, after.ScenarioSha256 is not null);
        return Convert.ToHexStringLower(SHA256.HashData(writer.Bytes()));
    }

    private static void WriteView(Writer writer, SinglePlayerReplayView? view)
    {
        writer.U8(view is null ? (byte)0 : view.CityOpen ? (byte)2 : (byte)1);
        if (view is null)
        {
            return;
        }

        writer.I32(view.Cursor.X);
        writer.I32(view.Cursor.Y);
        writer.Bool(view.SelectedCity.HasValue);
        if (view.SelectedCity is { } city)
        {
            writer.U16(city.Slot.Value);
            writer.U32(city.Token.Value);
        }
    }

    private static SinglePlayerReplayView? ReadView(ref Reader reader, bool cityWindows)
    {
        byte tag = reader.U8();
        if (tag > (cityWindows ? 2 : 1))
        { throw new ArgumentException("Invalid replay view tag."); }
        if (tag == 0)
        {
            return null;
        }

        var cursor = new MapPoint(reader.I32(), reader.I32());
        CityTarget? city = reader.Bool() ? new(new(reader.U16()), new(reader.U32())) : null;
        return new(cursor, city) { CityOpen = tag == 2 };
    }

    private static void WriteBoundary(Writer w, SinglePlayerReplayBoundary b, bool scenarios)
    {
        w.Id(b.Session);
        w.U8(b.Observer);
        w.U64(b.Revision);
        w.Id(b.NextCommand);
        w.Id(b.NextInteraction);
        w.Id(b.NextController);
        w.Hash(b.GameplaySha256);
        w.Hash(b.PresentationSha256);
        w.Hash(b.CommandsSha256);
        w.Bool(b.Ready);
        w.Bool(b.NeedsInput);
        w.Bool(b.Stopped);
        if (b.CompletedRounds < 0)
        {
            throw new ArgumentException("Negative replay round count.");
        }

        w.U64((ulong)b.CompletedRounds);
        if (scenarios)
        { w.Hash(b.ScenarioSha256 ?? throw new ArgumentException("Missing scenario replay audit")); }
        else if (b.ScenarioSha256 is not null)
        { throw new ArgumentException("Mixed replay profiles"); }
    }

    private static SinglePlayerReplayBoundary ReadBoundary(ref Reader r, bool scenarios)
    {
        ulong session = r.Id();
        byte observer = r.U8();
        ulong revision = r.U64();
        ulong command = r.Id(), interaction = r.Id(), controller = r.Id();
        string gameplay = r.Hash(), presentation = r.Hash(), commands = r.Hash();
        bool ready = r.Bool(), needsInput = r.Bool(), stopped = r.Bool();
        ulong rounds = r.U64();
        if (rounds > long.MaxValue)
        {
            throw new ArgumentException("Invalid replay round count.");
        }

        return new(session, observer, revision, command, interaction, controller, gameplay, presentation, commands,
            ready, needsInput, stopped, (long)rounds)
        { ScenarioSha256 = scenarios ? r.Hash() : null };
    }

    private static void WriteStep(Writer w, LocalReplayStep step)
    {
        switch (step)
        {
            case LocalReplayStep.Submit s:
                w.U8(0);
                w.Enum(s.Controller);
                w.Text(s.Request.Name);
                w.Count(s.Request.Arguments.Count, 256);
                foreach (var value in s.Request.Arguments)
                {
                    WriteValue(w, value);
                }

                w.Id(s.Command.Value);
                w.Enum(s.Status);
                w.Text(s.Code);
                break;
            case LocalReplayStep.Reply s:
                w.U8(1);
                w.Enum(s.Controller);
                w.U64(s.Interaction.Value);
                w.I32(s.Choice);
                WriteReceipt(w, s.Receipt);
                break;
            case LocalReplayStep.TextReply s:
                w.U8(2);
                w.Enum(s.Controller);
                w.U64(s.Interaction.Value);
                w.I32(s.Choice);
                w.Text(s.Text);
                WriteReceipt(w, s.Receipt);
                break;
            case LocalReplayStep.Cancel s:
                w.U8(3);
                w.Enum(s.Controller);
                w.U64(s.Command.Value);
                WriteReceipt(w, s.Receipt);
                break;
            case LocalReplayStep.Advance s:
                w.U8(4);
                w.Id(s.Command.Value);
                w.Enum(s.Status);
                w.Text(s.Code);
                w.Bool(s.Interaction.HasValue);
                if (s.Interaction is { } interaction)
                {
                    w.Id(interaction.Value);
                }

                w.Count(s.Effects, int.MaxValue);
                break;
            case LocalReplayStep.Timeout s:
                w.U8(5);
                w.Id(s.Interaction.Value);
                break;
            case LocalReplayStep.Retire s:
                w.U8(6);
                w.Id(s.Command.Value);
                break;
            default:
                throw new ArgumentException("Unsupported full-session replay step.");
        }
    }

    private static LocalReplayStep ReadStep(ref Reader r)
    {
        switch (r.U8())
        {
            case 0:
                var controller = r.Enum<ControllerKind>();
                string name = r.Text();
                var arguments = new NamedValue[r.Count(256)];
                for (int i = 0; i < arguments.Length; ++i)
                {
                    arguments[i] = ReadValue(ref r);
                }

                return new LocalReplayStep.Submit(controller, new(name, new(arguments)), new(r.Id()), r.Enum<CommandStatus>(), r.Text());
            case 1:
                return new LocalReplayStep.Reply(r.Enum<ControllerKind>(), new(r.U64()), r.I32(), ReadReceipt(ref r));
            case 2:
                return new LocalReplayStep.TextReply(r.Enum<ControllerKind>(), new(r.U64()), r.I32(), r.Text(), ReadReceipt(ref r));
            case 3:
                return new LocalReplayStep.Cancel(r.Enum<ControllerKind>(), new(r.U64()), ReadReceipt(ref r));
            case 4:
                var command = new CommandId(r.Id());
                var status = r.Enum<CommandStatus>();
                string code = r.Text();
                InteractionId? interaction = r.Bool() ? new(r.Id()) : null;
                return new LocalReplayStep.Advance(command, status, code, interaction, r.Count(int.MaxValue));
            case 5:
                return new LocalReplayStep.Timeout(new(r.Id()));
            case 6:
                return new LocalReplayStep.Retire(new(r.Id()));
            default:
                throw new ArgumentException("Unsupported full-session replay step.");
        }
    }

    private static void WriteReceipt(Writer w, InputReceipt receipt) { w.Bool(receipt.Accepted); w.Text(receipt.Code); }
    private static InputReceipt ReadReceipt(ref Reader r) => new(r.Bool(), r.Text());

    private static void WriteValue(Writer w, NamedValue value)
    {
        w.Text(value.Name);
        switch (value.Value)
        {
            case CommandValue.Integer v:
                w.U8(0);
                w.I32(v.Value);
                break;
            case CommandValue.Boolean v:
                w.U8(1);
                w.Bool(v.Value);
                break;
            case CommandValue.Text v:
                w.U8(2);
                w.Text(v.Value);
                break;
            case CommandValue.Civilization v:
                w.U8(3);
                w.U8(v.Value.Value);
                break;
            case CommandValue.Unit v:
                w.U8(4);
                w.U16(v.Value.Slot.Value);
                w.U32(v.Value.Token.Value);
                break;
            case CommandValue.City v:
                w.U8(5);
                w.U16(v.Value.Slot.Value);
                w.U32(v.Value.Token.Value);
                break;
            default:
                throw new ArgumentException("Unknown replay command value.");
        }
    }

    private static NamedValue ReadValue(ref Reader r)
    {
        string name = r.Text();
        CommandValue value = r.U8() switch
        {
            0 => new CommandValue.Integer(r.I32()),
            1 => new CommandValue.Boolean(r.Bool()),
            2 => new CommandValue.Text(r.Text()),
            3 => new CommandValue.Civilization(new(r.U8())),
            4 => new CommandValue.Unit(new(new(r.U16()), new(r.U32()))),
            5 => new CommandValue.City(new(new(r.U16()), new(r.U32()))),
            _ => throw new ArgumentException("Unknown replay command value.")
        };
        return new(name, value);
    }

    // Match the live journal's conservative retained-object accounting as well as the
    // wire byte limit. Small encoded arguments must not amplify into unbounded objects.
    private sealed class FrameBudget
    {
        private long remaining = MaximumTapeBytes;
        private long advances;
        public void Spend(SinglePlayerReplayInput input)
        {
            long bytes = 1024 + ScenarioInputCost(input) + EventEditorInputCost(input) + AdvanceRuleInputCost(input)
                + ImprovementRuleInputCost(input) + UnitRuleInputCost(input) + TerrainRuleInputCost(input) + TribeRuleInputCost(input) + CosmicRuleInputCost(input) + UnitSoundInputCost(input) + UnitAssetInputCost(input) + RuleAssetInputCost(input) + RuleAssetExportInputCost(input) + PixelAssetInputCost(input);
            void Text(string value)
            {
                if (value is null || value.Length > MaximumText)
                {
                    throw new ArgumentException("Replay text budget exceeded.");
                }

                bytes += 32L + Encoding.UTF8.GetByteCount(value) * 2L;
            }
            switch (input)
            {
                case SinglePlayerReplayInput.GovernmentSelectionEditor government:
                    Text(government.Code);
                    break;
                case SinglePlayerReplayInput.ResearchCompletionEditor research:
                    Text(research.Code);
                    break;
                case SinglePlayerReplayInput.ResearchChoiceEditor research:
                    Text(research.Code);
                    break;
                case SinglePlayerReplayInput.ControlEditor control:
                    Text(control.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.DestructionEditor destruction:
                    Text(destruction.Code);
                    break;
                case SinglePlayerReplayInput.UnitCreationEditor creation:
                    Text(creation.Code);
                    break;
                case SinglePlayerReplayInput.TechnologyEditor technology:
                    Text(technology.Code);
                    break;
                case SinglePlayerReplayInput.TerrainEditor terrain:
                    Text(terrain.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.ScenarioMode mode:
                    Text(mode.Result.Receipt.Code);
                    if (mode.Edit.Folder is { } folder)
                    {
                        Text(folder);
                    }

                    break;
                case SinglePlayerReplayInput.ScenarioEditor scenario:
                    Text(scenario.Receipt.Code);
                    if (scenario.Edit.Text is { } name)
                    {
                        Text(name);
                    }

                    break;
                case SinglePlayerReplayInput.CivilizationEditor civilization:
                    Text(civilization.Receipt.Code);
                    if (civilization.Edit.Names is { } names)
                    { Text(names.Leader); Text(names.Plural); Text(names.Adjective); }
                    break;
                case SinglePlayerReplayInput.Editor edit:
                    Text(edit.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.AdvanceRun run:
                    if (run.Count is < 1 or > MaximumFrames || (advances += run.Count) > MaximumAdvanceSteps)
                    { throw new ArgumentException("Replay advance-run limit exceeded."); }
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Submit submit }:
                    if (submit.Request.Arguments.Count > 256)
                    {
                        throw new ArgumentException("Replay argument budget exceeded.");
                    }

                    Text(submit.Request.Name);
                    Text(submit.Code);
                    foreach (var argument in submit.Request.Arguments)
                    {
                        bytes += 128;
                        Text(argument.Name);
                        if (argument.Value is CommandValue.Text text)
                        {
                            Text(text.Value);
                        }
                    }
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.TextReply reply }:
                    Text(reply.Text);
                    Text(reply.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Reply reply }:
                    Text(reply.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Cancel cancel }:
                    Text(cancel.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Advance advance }:
                    Text(advance.Code);
                    break;
                case SinglePlayerReplayInput.Save save:
                    Text(save.Path);
                    break;
            }
            if (bytes > remaining)
            {
                throw new ArgumentException("Replay retained-value budget exceeded.");
            }

            remaining -= bytes;
        }
    }

    private sealed class Writer(int maximum)
    {
        private readonly ByteWriter writer = new();
        private void Reserve(int count)
        {
            if (count < 0 || count > maximum - writer.Count)
            {
                throw new ArgumentException("Replay byte budget exceeded.");
            }
        }
        public byte[] Bytes() => writer.ToArray();
        public void Raw(ReadOnlySpan<byte> bytes) { Reserve(bytes.Length); writer.Append(bytes); }
        public void U8(byte value) { Reserve(1); writer.U8(value); }
        public void U16(ushort value) { Reserve(2); writer.U16(value); }
        public void U32(uint value) { Reserve(4); writer.U32(value); }
        public void U64(ulong value) { Reserve(8); writer.U64(value); }
        public void I32(int value) { Reserve(4); writer.I32(value); }
        public void Bool(bool value) => U8(value ? (byte)1 : (byte)0);
        public void Id(ulong value) { if (value == 0) { throw new ArgumentException("Zero replay identity."); } U64(value); }
        public void Count(int value, int limit)
        {
            if (value < 0 || value > limit)
            {
                throw new ArgumentException("Replay count exceeds limit.");
            }

            I32(value);
        }
        public void Enum<T>(T value) where T : struct, Enum
        {
            if (!System.Enum.IsDefined(value))
            {
                throw new ArgumentException("Unknown replay enum value.");
            }

            U8(Convert.ToByte(value));
        }
        public void Hash(string value)
        {
            if (value is not { Length: 64 } || value.Any(c => c is not (>= '0' and <= '9' or >= 'a' and <= 'f')))
            {
                throw new ArgumentException("Invalid replay hash.");
            }

            Raw(Convert.FromHexString(value));
        }
        public void Text(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            Count(value.Length, MaximumText);
            Reserve(value.Length * 2);
            // Encode code units explicitly: rejected requests may contain lone surrogates.
            foreach (char c in value)
            {
                writer.U16(c);
            }
        }
    }

    private ref struct Reader(ReadOnlySpan<byte> bytes)
    {
        private ByteReader reader = new(bytes);
        public readonly int Remaining => reader.Remaining.Length;
        public ReadOnlySpan<byte> Raw(int count) => reader.Take(count);
        public byte U8() => reader.U8();
        public ushort U16() => reader.U16();
        public uint U32() => reader.U32();
        public ulong U64() => reader.U64();
        public int I32() => reader.I32();
        public bool Bool() => U8() switch { 0 => false, 1 => true, _ => throw new ArgumentException("Invalid replay boolean.") };
        public ulong Id() { ulong value = U64(); return value != 0 ? value : throw new ArgumentException("Zero replay identity."); }
        public int Count(int limit)
        {
            int value = I32();
            return value >= 0 && value <= limit ? value : throw new ArgumentException("Replay count exceeds limit.");
        }
        public T Enum<T>() where T : struct, Enum
        {
            var value = (T)System.Enum.ToObject(typeof(T), U8());
            return System.Enum.IsDefined(value) ? value : throw new ArgumentException("Unknown replay enum value.");
        }
        public string Hash() => Convert.ToHexStringLower(Raw(32));
        public string Text()
        {
            int count = Count(MaximumText);
            var raw = new ByteReader(Raw(count * 2));
            var chars = new char[count];
            for (int i = 0; i < count; ++i)
            {
                chars[i] = (char)raw.U16();
            }

            return new(chars);
        }
        public readonly void End()
        {
            if (Remaining != 0)
            {
                throw new ArgumentException("Trailing replay bytes.");
            }
        }
    }
}
