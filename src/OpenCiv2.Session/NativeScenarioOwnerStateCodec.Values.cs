using OpenCiv2.Contracts;
using OpenCiv2.IO;
namespace OpenCiv2.Session;
// Explicit OC2OWN01 v1 field order; see native-owner-state-schema.json.
public static partial class NativeScenarioOwnerStateCodec
{
    private static void Write(ByteWriter output, global::OpenCiv2.Session.SinglePlayerOwnerState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Frontend));
        Write(output, Required(value.Counters));
        Write(output, Required(value.PlayerCommands));
        Write(output, Required(value.Updates));
        Write(output, Required(value.DeliveredEffects));
        Write(output, Required(value.Notices));
        Write(output, Required(value.CityReports));
        Write(output, Required(value.AdvisorReports));
        Budget(output);
    }
    private static global::OpenCiv2.Session.SinglePlayerOwnerState ReadSinglePlayerOwnerState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadClientIdentity(ref input));
        var field1 = Required(ReadCheckpointCounters(ref input));
        var field2 = Required(ReadOwnedListTerminalPlayerCommand(ref input));
        var field3 = Required(ReadOwnedListCommandUpdate(ref input));
        var field4 = Required(ReadOwnedListKeyValuePairCommandIdInt32(ref input));
        var field5 = Required(ReadOwnedListKeyValuePairCivilizationSlotPlayerNoticeState(ref input));
        var field6 = Required(ReadOwnedListKeyValuePairCityTargetPreparedCityReport(ref input));
        var field7 = Required(ReadOwnedListKeyValuePairValueTupleCivilizationSlotAdvisorKindPreparedAdvisorReport(ref input));
        return new global::OpenCiv2.Session.SinglePlayerOwnerState(field0, field1, field2, field3, field4, field5, field6, field7);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Session.ClassicFileSnapshot? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Working));
        Write(output, Required(value.Search));
        Write(output, Required(value.Home));
        Write(output, Required(value.TextExtension));
        Write(output, Required(value.Extension));
        Write(output, Required(value.OpenedPath));
        Write(output, Required(value.ScenarioDirectory));
        Write(output, Required(value.DefaultGameStem));
        Write(output, Required(value.GameStem));
        Write(output, Required(value.LoadedFilename));
        Write(output, Required(value.RememberedSubdirectory));
        Write(output, value.Starts);
        Write(output, value.Cursor);
        Write(output, Required(value.PackedLayout));
        Write(output, value.CurrentScreen);
        Write(output, value.Records);
        Write(output, value.RetainedRegions);
        Write(output, Required(value.Events));
        Budget(output);
    }
    private static global::OpenCiv2.Session.ClassicFileSnapshot ReadClassicFileSnapshot(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadString(ref input));
        var field1 = Required(ReadString(ref input));
        var field2 = Required(ReadString(ref input));
        var field3 = Required(ReadString(ref input));
        var field4 = Required(ReadString(ref input));
        var field5 = Required(ReadString(ref input));
        var field6 = Required(ReadString(ref input));
        var field7 = Required(ReadString(ref input));
        var field8 = Required(ReadString(ref input));
        var field9 = Required(ReadString(ref input));
        var field10 = Required(ReadString(ref input));
        var field11 = ReadStartingPositions(ref input);
        var field12 = ReadMapPoint(ref input);
        var field13 = Required(ReadSavedLayout(ref input));
        var field14 = ReadRectangle(ref input);
        var field15 = ReadRecordCompatibilityState(ref input);
        var field16 = ReadOwnedListStoredRegionSummary(ref input);
        var field17 = Required(ReadOwnedListClassicEventSnapshot(ref input));
        return new global::OpenCiv2.Session.ClassicFileSnapshot(field0, field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14, field15, field16, field17);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Session.SinglePlayerInputState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.InputHandled);
        Write(output, Required(value.Round));
        Budget(output);
    }
    private static global::OpenCiv2.Session.SinglePlayerInputState ReadSinglePlayerInputState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadBoolean(ref input);
        var field1 = Required(ReadSinglePlayerRoundInputState(ref input));
        return new global::OpenCiv2.Session.SinglePlayerInputState(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Session.NativeEventBindingState? value, bool edited = false)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Owner));
        Write(output, Required(value.Source));
        Write(output, Required(value.Events));
        Write(output, Required(value.Rules));
        Write(output, Required(value.CivilizationNames));
        Require(edited == (value.EditedSounds is not null), "event binding version mismatch");
        if (edited)
        {
            Count(output, value.EditedSounds!.Count);
            foreach (string? sound in value.EditedSounds)
            { Write(output, sound); }
        }
        Budget(output);
    }
    private static global::OpenCiv2.Session.NativeEventBindingState ReadNativeEventBindingState(ref ByteReader input, bool edited = false)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadPackIdentity(ref input));
        var field1 = Required(ReadFileReceipt(ref input));
        var field2 = Required(ReadOwnedListString(ref input));
        var field3 = Required(ReadRuleDefinitions(ref input));
        var field4 = Required(ReadOwnedListString(ref input));
        OpenCiv2.Base.OwnedList<string?>? sounds = null;
        if (edited)
        {
            int count = Count(ref input);
            Require(count == field2.Count && count <= OpenCiv2.Formats.NativeEventSnapshotCodec.MaximumEvents, "invalid edited event count");
            var values = new string?[count];
            for (int i = 0; i < count; ++i)
            { values[i] = ReadString(ref input); }
            sounds = new(values);
        }
        return new global::OpenCiv2.Session.NativeEventBindingState(field0, field1, field2, field3, field4)
        { EditedSounds = sounds };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Session.PreferenceSnapshot value)
    {
        Write(output, value.Ordinary);
        Write(output, value.Multiplayer);
        Write(output, value.ImportedOrdinary);
        Budget(output);
    }
    private static global::OpenCiv2.Session.PreferenceSnapshot ReadPreferenceSnapshot(ref ByteReader input)
    {
        var field0 = ReadOrdinaryPreferences(ref input);
        var field1 = ReadMultiplayerPreferences(ref input);
        var field2 = ReadStoredOrdinaryPreferences(ref input);
        return new global::OpenCiv2.Session.PreferenceSnapshot(field0, field1) { ImportedOrdinary = field2 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.GameRuleIdentity? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Format));
        Write(output, Required(value.Target));
        Write(output, Required(value.BundleId));
        Write(output, Required(value.Revision));
        Write(output, value.CustomMode);
        Write(output, Required(value.GameplaySha256));
        Write(output, Required(value.BehaviorSha256));
        Write(output, Required(value.BindingSha256));
        Write(output, Required(value.RulesSha256));
        Write(output, value.HookBindingsSha256);
        Write(output, value.HookProviderSha256);
        Write(output, value.CalculationBindingsSha256);
        Write(output, value.CalculationProviderSha256);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.GameRuleIdentity ReadGameRuleIdentity(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadString(ref input));
        var field1 = Required(ReadString(ref input));
        var field2 = Required(ReadString(ref input));
        var field3 = Required(ReadString(ref input));
        var field4 = ReadBoolean(ref input);
        var field5 = Required(ReadString(ref input));
        var field6 = Required(ReadString(ref input));
        var field7 = Required(ReadString(ref input));
        var field8 = Required(ReadString(ref input));
        var field9 = ReadString(ref input);
        var field10 = ReadString(ref input);
        var field11 = ReadString(ref input);
        var field12 = ReadString(ref input);
        return new global::OpenCiv2.Contracts.GameRuleIdentity(field0, field1, field2, field3, field4, field5, field6, field7, field8) { HookBindingsSha256 = field9, HookProviderSha256 = field10, CalculationBindingsSha256 = field11, CalculationProviderSha256 = field12 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.ClientIdentity? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Runtime);
        Write(output, value.Session);
        Write(output, value.Participant);
        Write(output, value.Controller);
        Write(output, value.Observer);
        Write(output, value.Kind);
        Write(output, value.Access);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.ClientIdentity ReadClientIdentity(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadRuntimeId(ref input);
        var field1 = ReadSessionId(ref input);
        var field2 = ReadParticipantId(ref input);
        var field3 = ReadControllerId(ref input);
        var field4 = ReadCivilizationSlot(ref input);
        var field5 = ReadControllerKind(ref input);
        var field6 = ReadAccessClass(ref input);
        return new global::OpenCiv2.Contracts.ClientIdentity(field0, field1, field2, field3, field4, field5, field6);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.CheckpointCounters? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Session);
        Write(output, value.Participant);
        Write(output, value.Controller);
        Write(output, value.Command);
        Write(output, value.Interaction);
        Write(output, value.Revision);
        Budget(output);
    }
    private static global::OpenCiv2.Formats.CheckpointCounters ReadCheckpointCounters(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt64(ref input);
        var field1 = ReadUInt64(ref input);
        var field2 = ReadUInt64(ref input);
        var field3 = ReadUInt64(ref input);
        var field4 = ReadUInt64(ref input);
        var field5 = ReadUInt64(ref input);
        return new global::OpenCiv2.Formats.CheckpointCounters(field0, field1, field2, field3, field4, field5);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Session.TerminalPlayerCommand>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Session.TerminalPlayerCommand> ReadOwnedListTerminalPlayerCommand(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Session.TerminalPlayerCommand[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadTerminalPlayerCommand(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CommandUpdate>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CommandUpdate> ReadOwnedListCommandUpdate(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.CommandUpdate[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadCommandUpdate(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<OpenCiv2.Base.CommandId, System.Int32>>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<OpenCiv2.Base.CommandId, System.Int32>> ReadOwnedListKeyValuePairCommandIdInt32(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.Collections.Generic.KeyValuePair<OpenCiv2.Base.CommandId, System.Int32>[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadKeyValuePairCommandIdInt32(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Session.PlayerNoticeState>>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Session.PlayerNoticeState>> ReadOwnedListKeyValuePairCivilizationSlotPlayerNoticeState(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Session.PlayerNoticeState>[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadKeyValuePairCivilizationSlotPlayerNoticeState(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityTarget, OpenCiv2.Contracts.PreparedCityReport>>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityTarget, OpenCiv2.Contracts.PreparedCityReport>> ReadOwnedListKeyValuePairCityTargetPreparedCityReport(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityTarget, OpenCiv2.Contracts.PreparedCityReport>[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadKeyValuePairCityTargetPreparedCityReport(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<System.ValueTuple<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Contracts.AdvisorKind>, OpenCiv2.Contracts.PreparedAdvisorReport>>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<System.ValueTuple<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Contracts.AdvisorKind>, OpenCiv2.Contracts.PreparedAdvisorReport>> ReadOwnedListKeyValuePairValueTupleCivilizationSlotAdvisorKindPreparedAdvisorReport(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.Collections.Generic.KeyValuePair<System.ValueTuple<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Contracts.AdvisorKind>, OpenCiv2.Contracts.PreparedAdvisorReport>[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadKeyValuePairValueTupleCivilizationSlotAdvisorKindPreparedAdvisorReport(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.State.StartingPositions value)
    {
        Write(output, value.Positions);
        Budget(output);
    }
    private static global::OpenCiv2.Core.State.StartingPositions ReadStartingPositions(ref ByteReader input)
    {
        var field0 = ReadTribeArrayMapPoint(ref input);
        return new global::OpenCiv2.Core.State.StartingPositions() { Positions = field0 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.MapPoint value)
    {
        Write(output, value.X);
        Write(output, value.Y);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.MapPoint ReadMapPoint(ref ByteReader input)
    {
        var field0 = ReadInt32(ref input);
        var field1 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.MapPoint(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.SavedLayout? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Valid);
        Write(output, Required(value.Rectangles));
        Budget(output);
    }
    private static global::OpenCiv2.Formats.SavedLayout ReadSavedLayout(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt16(ref input);
        var field1 = Required(ReadOwnedListSavedRectangle(ref input));
        return new global::OpenCiv2.Formats.SavedLayout() { Valid = field0, Rectangles = field1 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.State.Rectangle value)
    {
        Write(output, value.Left);
        Write(output, value.Top);
        Write(output, value.Right);
        Write(output, value.Bottom);
        Budget(output);
    }
    private static global::OpenCiv2.Core.State.Rectangle ReadRectangle(ref ByteReader input)
    {
        var field0 = ReadInt32(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        return new global::OpenCiv2.Core.State.Rectangle(field0, field1, field2, field3);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.RecordCompatibilityState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Globals));
        Write(output, Required(value.Civilizations));
        Write(output, value.Scenario);
        Write(output, value.Multiplayer);
        Write(output, Required(value.Units));
        Write(output, Required(value.Cities));
        Write(output, value.Map);
        Budget(output);
    }
    private static global::OpenCiv2.Formats.RecordCompatibilityState ReadRecordCompatibilityState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadStoredGlobals(ref input));
        var field1 = Required(ReadOwnedListStoredCivilization(ref input));
        var field2 = ReadScenarioParameters(ref input);
        var field3 = ReadMultiplayerRecord(ref input);
        var field4 = Required(ReadOwnedListKeyValuePairUnitTokenStoredUnit(ref input));
        var field5 = Required(ReadOwnedListKeyValuePairCityTokenStoredCity(ref input));
        var field6 = ReadMapCompatibilityState(ref input);
        return new global::OpenCiv2.Formats.RecordCompatibilityState(field0, field1, field2, field3, field4, field5, field6);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Formats.StoredRegionSummary>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Formats.StoredRegionSummary> ReadOwnedListStoredRegionSummary(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Formats.StoredRegionSummary[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadStoredRegionSummary(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Session.ClassicEventSnapshot>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Session.ClassicEventSnapshot> ReadOwnedListClassicEventSnapshot(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Session.ClassicEventSnapshot[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadClassicEventSnapshot(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::System.Boolean value)
    {
        Flag(output, value);
        Budget(output);
    }
    private static global::System.Boolean ReadBoolean(ref ByteReader input)
    {
        return Flag(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Session.SinglePlayerRoundInputState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.CompletedRounds);
        Write(output, value.NextCivilization);
        Write(output, value.Civilization);
        Write(output, value.HumanMoved);
        Write(output, value.Fallback);
        Write(output, Required(value.Failure));
        Write(output, Required(value.Human));
        Budget(output);
    }
    private static global::OpenCiv2.Session.SinglePlayerRoundInputState ReadSinglePlayerRoundInputState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt64(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = ReadInt32(ref input);
        var field3 = ReadBoolean(ref input);
        var field4 = ReadBoolean(ref input);
        var field5 = Required(ReadString(ref input));
        var field6 = Required(ReadHumanMovementInputState(ref input));
        return new global::OpenCiv2.Session.SinglePlayerRoundInputState(field0, field1, field2, field3, field4, field5, field6);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.Content.PackIdentity? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Id));
        Write(output, Required(value.Revision));
        Write(output, Required(value.Sha256));
        Budget(output);
    }
    private static global::OpenCiv2.Formats.Content.PackIdentity ReadPackIdentity(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadString(ref input));
        var field1 = Required(ReadString(ref input));
        var field2 = Required(ReadString(ref input));
        return new global::OpenCiv2.Formats.Content.PackIdentity(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.Content.FileReceipt? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Path));
        Write(output, Required(value.Identity));
        Write(output, Required(value.Sha256));
        Budget(output);
    }
    private static global::OpenCiv2.Formats.Content.FileReceipt ReadFileReceipt(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadString(ref input));
        var field1 = Required(ReadString(ref input));
        var field2 = Required(ReadString(ref input));
        return new global::OpenCiv2.Formats.Content.FileReceipt(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.String>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.String> ReadOwnedListString(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.String[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadString(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.State.OrdinaryPreferences value)
    {
        Write(output, value.Rules);
        Write(output, value.DefaultLevel);
        Write(output, value.Tribe);
        Write(output, value.Difficulty);
        Write(output, value.Gender);
        Write(output, value.Science);
        Write(output, value.Tax);
        Write(output, value.GameOptions);
        Write(output, value.DisabledMessages);
        Write(output, value.Opponents);
        Write(output, value.Barbarians);
        Write(output, value.MapSize);
        Write(output, value.WorldParameters);
        Write(output, Required(value.Text));
        Write(output, value.AcceleratedStart);
        Write(output, value.RulesChoice);
        Budget(output);
    }
    private static global::OpenCiv2.Core.State.OrdinaryPreferences ReadOrdinaryPreferences(ref ByteReader input)
    {
        var field0 = ReadGameRules(ref input);
        var field1 = ReadInt16(ref input);
        var field2 = ReadInt16(ref input);
        var field3 = ReadDifficulty(ref input);
        var field4 = ReadGender(ref input);
        var field5 = ReadInt16(ref input);
        var field6 = ReadInt16(ref input);
        var field7 = ReadGameOptions(ref input);
        var field8 = ReadMessageSuppression(ref input);
        var field9 = ReadInt16(ref input);
        var field10 = ReadInt16(ref input);
        var field11 = ReadWorldSize(ref input);
        var field12 = ReadFixed5Int16(ref input);
        var field13 = Required(ReadString(ref input));
        var field14 = ReadInt16(ref input);
        var field15 = ReadRuleSelection(ref input);
        return new global::OpenCiv2.Core.State.OrdinaryPreferences() { Rules = field0, DefaultLevel = field1, Tribe = field2, Difficulty = field3, Gender = field4, Science = field5, Tax = field6, GameOptions = field7, DisabledMessages = field8, Opponents = field9, Barbarians = field10, MapSize = field11, WorldParameters = field12, Text = field13, AcceleratedStart = field14, RulesChoice = field15 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.State.MultiplayerPreferences value)
    {
        Write(output, value.KillOnRetirement);
        Write(output, value.ShowHumanStarts);
        Write(output, value.ChatFromStart);
        Write(output, value.Simultaneous);
        Write(output, value.MainMenu);
        Write(output, value.Type);
        Write(output, value.HotseatMenu);
        Write(output, value.LanMenu);
        Write(output, value.EmailMenu);
        Write(output, value.Protocol);
        Write(output, value.OpenGame);
        Write(output, Required(value.GameName));
        Write(output, Required(value.PlayerName));
        Write(output, Required(value.EmailAddress));
        Write(output, Required(value.IpAddress));
        Write(output, value.Timer);
        Write(output, Required(value.CustomTimer));
        Write(output, value.HotseatPlayers);
        Write(output, value.Parley);
        Write(output, value.Chat);
        Write(output, value.ClearChatNewGame);
        Write(output, value.ClearChatBoot);
        Write(output, value.DoubleProduction);
        Write(output, value.DoubleMovement);
        Budget(output);
    }
    private static global::OpenCiv2.Core.State.MultiplayerPreferences ReadMultiplayerPreferences(ref ByteReader input)
    {
        var field0 = ReadBoolean(ref input);
        var field1 = ReadBoolean(ref input);
        var field2 = ReadBoolean(ref input);
        var field3 = ReadBoolean(ref input);
        var field4 = ReadInt16(ref input);
        var field5 = ReadInt16(ref input);
        var field6 = ReadInt16(ref input);
        var field7 = ReadInt16(ref input);
        var field8 = ReadInt16(ref input);
        var field9 = ReadNetworkProtocol(ref input);
        var field10 = ReadBoolean(ref input);
        var field11 = Required(ReadString(ref input));
        var field12 = Required(ReadString(ref input));
        var field13 = Required(ReadString(ref input));
        var field14 = Required(ReadString(ref input));
        var field15 = ReadInt16(ref input);
        var field16 = Required(ReadString(ref input));
        var field17 = ReadInt16(ref input);
        var field18 = ReadRectangle(ref input);
        var field19 = ReadRectangle(ref input);
        var field20 = ReadBoolean(ref input);
        var field21 = ReadBoolean(ref input);
        var field22 = ReadBoolean(ref input);
        var field23 = ReadBoolean(ref input);
        return new global::OpenCiv2.Core.State.MultiplayerPreferences() { KillOnRetirement = field0, ShowHumanStarts = field1, ChatFromStart = field2, Simultaneous = field3, MainMenu = field4, Type = field5, HotseatMenu = field6, LanMenu = field7, EmailMenu = field8, Protocol = field9, OpenGame = field10, GameName = field11, PlayerName = field12, EmailAddress = field13, IpAddress = field14, Timer = field15, CustomTimer = field16, HotseatPlayers = field17, Parley = field18, Chat = field19, ClearChatNewGame = field20, ClearChatBoot = field21, DoubleProduction = field22, DoubleMovement = field23 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.StoredOrdinaryPreferences? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Rules);
        Write(output, value.DefaultLevel);
        Write(output, value.Difficulty);
        Write(output, value.Tribe);
        Write(output, value.Gender);
        Write(output, value.Science);
        Write(output, value.Tax);
        Write(output, value.GameOptions);
        Write(output, value.DisabledMessages);
        Write(output, value.Opponents);
        Write(output, value.MapSize);
        Write(output, value.Barbarians);
        Write(output, Required(value.WorldParameters));
        Write(output, Required(value.Text));
        Write(output, value.RulesChoice);
        Write(output, value.AcceleratedStart);
        Budget(output);
    }
    private static global::OpenCiv2.Formats.StoredOrdinaryPreferences ReadStoredOrdinaryPreferences(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt16(ref input);
        var field1 = ReadInt16(ref input);
        var field2 = ReadInt16(ref input);
        var field3 = ReadInt16(ref input);
        var field4 = ReadInt16(ref input);
        var field5 = ReadInt16(ref input);
        var field6 = ReadInt16(ref input);
        var field7 = ReadUInt32(ref input);
        var field8 = ReadUInt16(ref input);
        var field9 = ReadInt16(ref input);
        var field10 = ReadInt16(ref input);
        var field11 = ReadInt16(ref input);
        var field12 = Required(ReadOwnedListInt16(ref input));
        var field13 = Required(ReadOwnedListByte(ref input));
        var field14 = ReadInt16(ref input);
        var field15 = ReadInt16(ref input);
        return new global::OpenCiv2.Formats.StoredOrdinaryPreferences() { Rules = field0, DefaultLevel = field1, Difficulty = field2, Tribe = field3, Gender = field4, Science = field5, Tax = field6, GameOptions = field7, DisabledMessages = field8, Opponents = field9, MapSize = field10, Barbarians = field11, WorldParameters = field12, Text = field13, RulesChoice = field14, AcceleratedStart = field15 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.RuntimeId value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Base.RuntimeId ReadRuntimeId(ref ByteReader input)
    {
        var field0 = ReadUInt64(ref input);
        return new global::OpenCiv2.Base.RuntimeId(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.SessionId value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Base.SessionId ReadSessionId(ref ByteReader input)
    {
        var field0 = ReadUInt64(ref input);
        return new global::OpenCiv2.Base.SessionId(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.ParticipantId value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Base.ParticipantId ReadParticipantId(ref ByteReader input)
    {
        var field0 = ReadUInt64(ref input);
        return new global::OpenCiv2.Base.ParticipantId(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.ControllerId value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Base.ControllerId ReadControllerId(ref ByteReader input)
    {
        var field0 = ReadUInt64(ref input);
        return new global::OpenCiv2.Base.ControllerId(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CivilizationSlot value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CivilizationSlot ReadCivilizationSlot(ref ByteReader input)
    {
        var field0 = ReadByte(ref input);
        return new global::OpenCiv2.Contracts.CivilizationSlot(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.ControllerKind value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.ControllerKind ReadControllerKind(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.ControllerKind)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.AccessClass value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.AccessClass ReadAccessClass(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.AccessClass)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::System.UInt64 value)
    {
        output.U64(value);
        Budget(output);
    }
    private static global::System.UInt64 ReadUInt64(ref ByteReader input)
    {
        return input.U64();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Session.TerminalPlayerCommand? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Actor));
        Write(output, Required(value.Request));
        Write(output, Required(value.Descriptor));
        Write(output, Required(value.Update));
        Budget(output);
    }
    private static global::OpenCiv2.Session.TerminalPlayerCommand ReadTerminalPlayerCommand(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadCommandActor(ref input));
        var field1 = Required(ReadCommandRequest(ref input));
        var field2 = Required(ReadCommandDescriptor(ref input));
        var field3 = Required(ReadCommandUpdate(ref input));
        return new global::OpenCiv2.Session.TerminalPlayerCommand(field0, field1, field2, field3);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandUpdate? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Correlation);
        Write(output, value.Status);
        Write(output, Required(value.Code));
        Write(output, Required(value.Result));
        Write(output, value.Interaction);
        Write(output, Required(value.Committed));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandUpdate ReadCommandUpdate(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadCommandCorrelation(ref input);
        var field1 = ReadCommandStatus(ref input);
        var field2 = Required(ReadString(ref input));
        var field3 = Required(ReadOwnedListNamedValue(ref input));
        var field4 = ReadInteraction(ref input);
        var field5 = Required(ReadOwnedListEffect(ref input));
        return new global::OpenCiv2.Contracts.CommandUpdate(field0, field1, field2, field3, field4, field5);
    }
    private static void Write(ByteWriter output, global::System.Collections.Generic.KeyValuePair<OpenCiv2.Base.CommandId, System.Int32> value)
    {
        Write(output, value.Key);
        Write(output, value.Value);
        Budget(output);
    }
    private static global::System.Collections.Generic.KeyValuePair<OpenCiv2.Base.CommandId, System.Int32> ReadKeyValuePairCommandIdInt32(ref ByteReader input)
    {
        var field0 = ReadCommandId(ref input);
        var field1 = ReadInt32(ref input);
        return new global::System.Collections.Generic.KeyValuePair<OpenCiv2.Base.CommandId, System.Int32>(field0, field1);
    }
    private static void Write(ByteWriter output, global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Session.PlayerNoticeState> value)
    {
        Write(output, value.Key);
        Write(output, value.Value);
        Budget(output);
    }
    private static global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Session.PlayerNoticeState> ReadKeyValuePairCivilizationSlotPlayerNoticeState(ref ByteReader input)
    {
        var field0 = ReadCivilizationSlot(ref input);
        var field1 = ReadPlayerNoticeState(ref input);
        return new global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Session.PlayerNoticeState>(field0, field1);
    }
    private static void Write(ByteWriter output, global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityTarget, OpenCiv2.Contracts.PreparedCityReport> value)
    {
        Write(output, value.Key);
        Write(output, value.Value);
        Budget(output);
    }
    private static global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityTarget, OpenCiv2.Contracts.PreparedCityReport> ReadKeyValuePairCityTargetPreparedCityReport(ref ByteReader input)
    {
        var field0 = ReadCityTarget(ref input);
        var field1 = ReadPreparedCityReport(ref input);
        return new global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityTarget, OpenCiv2.Contracts.PreparedCityReport>(field0, field1);
    }
    private static void Write(ByteWriter output, global::System.Collections.Generic.KeyValuePair<System.ValueTuple<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Contracts.AdvisorKind>, OpenCiv2.Contracts.PreparedAdvisorReport> value)
    {
        Write(output, value.Key);
        Write(output, value.Value);
        Budget(output);
    }
    private static global::System.Collections.Generic.KeyValuePair<System.ValueTuple<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Contracts.AdvisorKind>, OpenCiv2.Contracts.PreparedAdvisorReport> ReadKeyValuePairValueTupleCivilizationSlotAdvisorKindPreparedAdvisorReport(ref ByteReader input)
    {
        var field0 = ReadValueTupleCivilizationSlotAdvisorKind(ref input);
        var field1 = ReadPreparedAdvisorReport(ref input);
        return new global::System.Collections.Generic.KeyValuePair<System.ValueTuple<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Contracts.AdvisorKind>, OpenCiv2.Contracts.PreparedAdvisorReport>(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.State.TribeArray<OpenCiv2.Contracts.MapPoint> value)
    {
        for (int i = 0; i < 21; ++i)
        { Write(output, value[i]); }
        Budget(output);
    }
    private static global::OpenCiv2.Core.State.TribeArray<OpenCiv2.Contracts.MapPoint> ReadTribeArrayMapPoint(ref ByteReader input)
    {
        var value = new global::OpenCiv2.Core.State.TribeArray<OpenCiv2.Contracts.MapPoint>();
        for (int i = 0; i < 21; ++i)
        { value[i] = ReadMapPoint(ref input); }
        return value;
    }
    private static void Write(ByteWriter output, global::System.Int32 value)
    {
        output.I32(value);
        Budget(output);
    }
    private static global::System.Int32 ReadInt32(ref ByteReader input)
    {
        return input.I32();
    }
    private static void Write(ByteWriter output, global::System.Int16 value)
    {
        output.I16(value);
        Budget(output);
    }
    private static global::System.Int16 ReadInt16(ref ByteReader input)
    {
        return input.I16();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Formats.SavedRectangle>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Formats.SavedRectangle> ReadOwnedListSavedRectangle(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Formats.SavedRectangle[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadSavedRectangle(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.StoredGlobals? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Rules);
        Write(output, value.GameOptions);
        Write(output, value.TransientFlags);
        Write(output, value.GameFlags);
        Write(output, value.MessageOptions);
        Write(output, value.ShownEventFlags);
        Write(output, value.Retained0e);
        Write(output, value.Turn);
        Write(output, value.Year);
        Write(output, value.FirstLaunchTurn);
        Write(output, value.ActiveUnit);
        Write(output, value.MovingUnit);
        Write(output, value.Multiplayer);
        Write(output, value.PlayerCiv);
        Write(output, value.SavedCurrentCiv);
        Write(output, value.TurnCiv);
        Write(output, value.ViewCiv);
        Write(output, value.RevealMap);
        Write(output, value.Difficulty);
        Write(output, value.BarbarianActivity);
        Write(output, value.CivsAlive);
        Write(output, value.HumanPlayers);
        Write(output, value.CivsAtStart);
        Write(output, value.NumEnemies);
        Write(output, value.WarmingCounter);
        Write(output, value.GlobalWarmings);
        Write(output, value.WarmingPollution);
        Write(output, value.PollutedTiles);
        Write(output, value.PeaceTurns);
        Write(output, value.UnitEnd);
        Write(output, value.CityEnd);
        Write(output, value.NumAdvances);
        Write(output, value.Retained34);
        Write(output, Required(value.FirstDiscoverer));
        Write(output, Required(value.AdvanceKnownBy));
        Write(output, Required(value.WonderCity));
        Write(output, value.NextHistoryTurn);
        Write(output, value.BestHumanRank);
        Write(output, value.WorstHumanRank);
        Write(output, Required(value.PowerRank));
        Write(output, Required(value.CivByRank));
        Budget(output);
    }
    private static global::OpenCiv2.Formats.StoredGlobals ReadStoredGlobals(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt16(ref input);
        var field1 = ReadUInt32(ref input);
        var field2 = ReadUInt16(ref input);
        var field3 = ReadUInt16(ref input);
        var field4 = ReadUInt16(ref input);
        var field5 = ReadUInt16(ref input);
        var field6 = ReadUInt16(ref input);
        var field7 = ReadInt16(ref input);
        var field8 = ReadInt16(ref input);
        var field9 = ReadInt16(ref input);
        var field10 = ReadInt16(ref input);
        var field11 = ReadInt16(ref input);
        var field12 = ReadByte(ref input);
        var field13 = ReadSByte(ref input);
        var field14 = ReadSByte(ref input);
        var field15 = ReadSByte(ref input);
        var field16 = ReadSByte(ref input);
        var field17 = ReadByte(ref input);
        var field18 = ReadByte(ref input);
        var field19 = ReadByte(ref input);
        var field20 = ReadByte(ref input);
        var field21 = ReadByte(ref input);
        var field22 = ReadByte(ref input);
        var field23 = ReadByte(ref input);
        var field24 = ReadSByte(ref input);
        var field25 = ReadSByte(ref input);
        var field26 = ReadInt16(ref input);
        var field27 = ReadInt16(ref input);
        var field28 = ReadInt16(ref input);
        var field29 = ReadInt16(ref input);
        var field30 = ReadInt16(ref input);
        var field31 = ReadInt16(ref input);
        var field32 = ReadInt16(ref input);
        var field33 = Required(ReadOwnedListByte(ref input));
        var field34 = Required(ReadOwnedListByte(ref input));
        var field35 = Required(ReadOwnedListInt16(ref input));
        var field36 = ReadInt16(ref input);
        var field37 = ReadByte(ref input);
        var field38 = ReadByte(ref input);
        var field39 = Required(ReadOwnedListByte(ref input));
        var field40 = Required(ReadOwnedListByte(ref input));
        return new global::OpenCiv2.Formats.StoredGlobals() { Rules = field0, GameOptions = field1, TransientFlags = field2, GameFlags = field3, MessageOptions = field4, ShownEventFlags = field5, Retained0e = field6, Turn = field7, Year = field8, FirstLaunchTurn = field9, ActiveUnit = field10, MovingUnit = field11, Multiplayer = field12, PlayerCiv = field13, SavedCurrentCiv = field14, TurnCiv = field15, ViewCiv = field16, RevealMap = field17, Difficulty = field18, BarbarianActivity = field19, CivsAlive = field20, HumanPlayers = field21, CivsAtStart = field22, NumEnemies = field23, WarmingCounter = field24, GlobalWarmings = field25, WarmingPollution = field26, PollutedTiles = field27, PeaceTurns = field28, UnitEnd = field29, CityEnd = field30, NumAdvances = field31, Retained34 = field32, FirstDiscoverer = field33, AdvanceKnownBy = field34, WonderCity = field35, NextHistoryTurn = field36, BestHumanRank = field37, WorstHumanRank = field38, PowerRank = field39, CivByRank = field40 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Formats.StoredCivilization>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Formats.StoredCivilization> ReadOwnedListStoredCivilization(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Formats.StoredCivilization[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadStoredCivilization(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.ScenarioParameters? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Flags);
        Write(output, Required(value.Name));
        Write(output, value.TechnologyParadigm);
        Write(output, value.YearIncrement);
        Write(output, value.StartYear);
        Write(output, value.MaximumTurns);
        Write(output, value.ObjectiveCiv);
        Write(output, Required(value.VictoryThresholds));
        Budget(output);
    }
    private static global::OpenCiv2.Formats.ScenarioParameters ReadScenarioParameters(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt16(ref input);
        var field1 = Required(ReadOwnedListByte(ref input));
        var field2 = ReadInt16(ref input);
        var field3 = ReadInt16(ref input);
        var field4 = ReadInt16(ref input);
        var field5 = ReadInt16(ref input);
        var field6 = ReadInt16(ref input);
        var field7 = Required(ReadOwnedListInt16(ref input));
        return new global::OpenCiv2.Formats.ScenarioParameters() { Flags = field0, Name = field1, TechnologyParadigm = field2, YearIncrement = field3, StartYear = field4, MaximumTurns = field5, ObjectiveCiv = field6, VictoryThresholds = field7 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.MultiplayerRecord? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.CenterX));
        Write(output, Required(value.CenterY));
        Write(output, Required(value.Introduced));
        Write(output, value.TurnTimeLimit);
        Write(output, Required(value.EncodedPasswords));
        Write(output, value.OpenGame);
        Write(output, value.KillOnRetirement);
        Write(output, value.ShowHumanStarts);
        Write(output, value.ChatFromStart);
        Write(output, value.Simultaneous);
        Write(output, value.CheatTurnTime);
        Write(output, Required(value.Retained142));
        Write(output, Required(value.Emails));
        Write(output, Required(value.PlayerSetup));
        Write(output, value.ResumeCiv);
        Write(output, value.Retained465);
        Write(output, value.ResumeEvent);
        Write(output, value.AutoplayActive);
        Write(output, value.AutoplayTurns);
        Write(output, value.DoubleProduction);
        Write(output, value.DoubleMovement);
        Write(output, value.ClaimedHumans);
        Write(output, Required(value.Retained472));
        Budget(output);
    }
    private static global::OpenCiv2.Formats.MultiplayerRecord ReadMultiplayerRecord(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadOwnedListInt16(ref input));
        var field1 = Required(ReadOwnedListInt16(ref input));
        var field2 = Required(ReadOwnedListInt16(ref input));
        var field3 = ReadInt32(ref input);
        var field4 = Required(ReadOwnedListByte(ref input));
        var field5 = ReadInt16(ref input);
        var field6 = ReadInt16(ref input);
        var field7 = ReadInt16(ref input);
        var field8 = ReadInt16(ref input);
        var field9 = ReadInt16(ref input);
        var field10 = ReadInt32(ref input);
        var field11 = Required(ReadOwnedListByte(ref input));
        var field12 = Required(ReadOwnedListOwnedListByte(ref input));
        var field13 = Required(ReadOwnedListOwnedListByte(ref input));
        var field14 = ReadByte(ref input);
        var field15 = ReadByte(ref input);
        var field16 = ReadInt16(ref input);
        var field17 = ReadInt16(ref input);
        var field18 = ReadInt16(ref input);
        var field19 = ReadInt16(ref input);
        var field20 = ReadInt16(ref input);
        var field21 = ReadInt16(ref input);
        var field22 = Required(ReadOwnedListByte(ref input));
        return new global::OpenCiv2.Formats.MultiplayerRecord() { CenterX = field0, CenterY = field1, Introduced = field2, TurnTimeLimit = field3, EncodedPasswords = field4, OpenGame = field5, KillOnRetirement = field6, ShowHumanStarts = field7, ChatFromStart = field8, Simultaneous = field9, CheatTurnTime = field10, Retained142 = field11, Emails = field12, PlayerSetup = field13, ResumeCiv = field14, Retained465 = field15, ResumeEvent = field16, AutoplayActive = field17, AutoplayTurns = field18, DoubleProduction = field19, DoubleMovement = field20, ClaimedHumans = field21, Retained472 = field22 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.UnitToken, OpenCiv2.Formats.StoredUnit>>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.UnitToken, OpenCiv2.Formats.StoredUnit>> ReadOwnedListKeyValuePairUnitTokenStoredUnit(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.UnitToken, OpenCiv2.Formats.StoredUnit>[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadKeyValuePairUnitTokenStoredUnit(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityToken, OpenCiv2.Formats.StoredCity>>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityToken, OpenCiv2.Formats.StoredCity>> ReadOwnedListKeyValuePairCityTokenStoredCity(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityToken, OpenCiv2.Formats.StoredCity>[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadKeyValuePairCityTokenStoredCity(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.MapCompatibilityState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.TilesBound);
        Write(output, Required(value.Tiles));
        Write(output, value.Fallback);
        Write(output, value.RegionsBound);
        Write(output, value.Regions);
        Write(output, value.RetainedRegions);
        Budget(output);
    }
    private static global::OpenCiv2.Formats.MapCompatibilityState ReadMapCompatibilityState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadBoolean(ref input);
        var field1 = Required(ReadOwnedListStoredTile(ref input));
        var field2 = ReadStoredTile(ref input);
        var field3 = ReadBoolean(ref input);
        var field4 = ReadOwnedListStoredRegionSummary(ref input);
        var field5 = ReadOwnedListStoredRegionSummary(ref input);
        return new global::OpenCiv2.Formats.MapCompatibilityState(field0, field1, field2, field3, field4, field5);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.StoredRegionSummary? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Land);
        Write(output, value.Fertile);
        Write(output, value.Water);
        Write(output, value.NeighboringWater);
        Write(output, Required(value.Retained));
        Budget(output);
    }
    private static global::OpenCiv2.Formats.StoredRegionSummary ReadStoredRegionSummary(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt16(ref input);
        var field1 = ReadInt16(ref input);
        var field2 = ReadInt16(ref input);
        var field3 = ReadUInt64(ref input);
        var field4 = Required(ReadOwnedListByte(ref input));
        return new global::OpenCiv2.Formats.StoredRegionSummary(field0, field1, field2, field3, field4);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Session.ClassicEventSnapshot? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Identity);
        Write(output, Required(value.Retained));
        Write(output, value.Record);
        Budget(output);
    }
    private static global::OpenCiv2.Session.ClassicEventSnapshot ReadClassicEventSnapshot(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt64(ref input);
        var field1 = Required(ReadOwnedListByte(ref input));
        var field2 = ReadEventRecord(ref input);
        return new global::OpenCiv2.Session.ClassicEventSnapshot(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::System.Int64 value)
    {
        output.U64(unchecked((ulong)value));
        Budget(output);
    }
    private static global::System.Int64 ReadInt64(ref ByteReader input)
    {
        return unchecked((long)input.U64());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.HumanMovementInputState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.PreviousBound);
        Write(output, value.Iteration);
        Write(output, value.Observer);
        Write(output, value.WaitedForInput);
        Write(output, value.StopRequested);
        Write(output, value.View);
        Write(output, value.Active);
        Write(output, Required(value.PresentationFailures));
        Budget(output);
    }
    private static global::OpenCiv2.Core.HumanMovementInputState ReadHumanMovementInputState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = ReadInt32(ref input);
        var field3 = ReadBoolean(ref input);
        var field4 = ReadBoolean(ref input);
        var field5 = ReadHumanMovementView(ref input);
        var field6 = ReadActiveUnitInputState(ref input);
        var field7 = Required(ReadOwnedListString(ref input));
        return new global::OpenCiv2.Core.HumanMovementInputState(field0, field1, field2, field3, field4, field5, field6, field7);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.State.GameRules value)
    {
        Write(output, value.ExpandedBarbarianTypes);
        Write(output, value.NormalCombat);
        Write(output, value.Bloodlust);
        Write(output, value.NoRestart);
        Write(output, value.FlatWorld);
        Budget(output);
    }
    private static global::OpenCiv2.Core.State.GameRules ReadGameRules(ref ByteReader input)
    {
        var field0 = ReadBoolean(ref input);
        var field1 = ReadBoolean(ref input);
        var field2 = ReadBoolean(ref input);
        var field3 = ReadBoolean(ref input);
        var field4 = ReadBoolean(ref input);
        return new global::OpenCiv2.Core.State.GameRules() { ExpandedBarbarianTypes = field0, NormalCombat = field1, Bloodlust = field2, NoRestart = field3, FlatWorld = field4 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.Difficulty value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.Difficulty ReadDifficulty(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.Difficulty)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.Gender value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.Gender ReadGender(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.Gender)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.State.GameOptions value)
    {
        Write(output, value.Music);
        Write(output, value.Sound);
        Write(output, value.Grid);
        Write(output, value.EnterClosesCity);
        Write(output, value.MouseGoTo);
        Write(output, value.Tutorial);
        Write(output, value.Advice);
        Write(output, value.FastSlide);
        Write(output, value.SkipEnemyPauses);
        Write(output, value.EnemyMoves);
        Write(output, value.Autosave);
        Write(output, value.Wait);
        Write(output, value.CheatMode);
        Write(output, value.WonderMovies);
        Write(output, value.Throne);
        Write(output, value.Diplomacy);
        Write(output, value.AdvanceCivilopedia);
        Write(output, value.Council);
        Write(output, value.Heralds);
        Budget(output);
    }
    private static global::OpenCiv2.Core.State.GameOptions ReadGameOptions(ref ByteReader input)
    {
        var field0 = ReadBoolean(ref input);
        var field1 = ReadBoolean(ref input);
        var field2 = ReadBoolean(ref input);
        var field3 = ReadBoolean(ref input);
        var field4 = ReadBoolean(ref input);
        var field5 = ReadBoolean(ref input);
        var field6 = ReadBoolean(ref input);
        var field7 = ReadBoolean(ref input);
        var field8 = ReadBoolean(ref input);
        var field9 = ReadBoolean(ref input);
        var field10 = ReadBoolean(ref input);
        var field11 = ReadBoolean(ref input);
        var field12 = ReadBoolean(ref input);
        var field13 = ReadBoolean(ref input);
        var field14 = ReadBoolean(ref input);
        var field15 = ReadBoolean(ref input);
        var field16 = ReadBoolean(ref input);
        var field17 = ReadBoolean(ref input);
        var field18 = ReadBoolean(ref input);
        return new global::OpenCiv2.Core.State.GameOptions() { Music = field0, Sound = field1, Grid = field2, EnterClosesCity = field3, MouseGoTo = field4, Tutorial = field5, Advice = field6, FastSlide = field7, SkipEnemyPauses = field8, EnemyMoves = field9, Autosave = field10, Wait = field11, CheatMode = field12, WonderMovies = field13, Throne = field14, Diplomacy = field15, AdvanceCivilopedia = field16, Council = field17, Heralds = field18 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.State.MessageSuppression value)
    {
        Write(output, value.GrowthHalted);
        Write(output, value.ImprovementBuilt);
        Write(output, value.UnitBuilt);
        Write(output, value.InvalidBuild);
        Write(output, value.Disorder);
        Write(output, value.OrderRestored);
        Write(output, value.Celebration);
        Write(output, value.FoodLow);
        Write(output, value.Pollution);
        Write(output, value.ProductionPenalty);
        Write(output, value.ZoomToCity);
        Budget(output);
    }
    private static global::OpenCiv2.Core.State.MessageSuppression ReadMessageSuppression(ref ByteReader input)
    {
        var field0 = ReadBoolean(ref input);
        var field1 = ReadBoolean(ref input);
        var field2 = ReadBoolean(ref input);
        var field3 = ReadBoolean(ref input);
        var field4 = ReadBoolean(ref input);
        var field5 = ReadBoolean(ref input);
        var field6 = ReadBoolean(ref input);
        var field7 = ReadBoolean(ref input);
        var field8 = ReadBoolean(ref input);
        var field9 = ReadBoolean(ref input);
        var field10 = ReadBoolean(ref input);
        return new global::OpenCiv2.Core.State.MessageSuppression() { GrowthHalted = field0, ImprovementBuilt = field1, UnitBuilt = field2, InvalidBuild = field3, Disorder = field4, OrderRestored = field5, Celebration = field6, FoodLow = field7, Pollution = field8, ProductionPenalty = field9, ZoomToCity = field10 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.WorldSize value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.WorldSize ReadWorldSize(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.WorldSize)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.State.Fixed5<System.Int16> value)
    {
        for (int i = 0; i < 5; ++i)
        { Write(output, value[i]); }
        Budget(output);
    }
    private static global::OpenCiv2.Core.State.Fixed5<System.Int16> ReadFixed5Int16(ref ByteReader input)
    {
        var value = new global::OpenCiv2.Core.State.Fixed5<System.Int16>();
        for (int i = 0; i < 5; ++i)
        { value[i] = ReadInt16(ref input); }
        return value;
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.RuleSelection value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.RuleSelection ReadRuleSelection(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.RuleSelection)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.NetworkProtocol value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.NetworkProtocol ReadNetworkProtocol(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.NetworkProtocol)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::System.UInt16 value)
    {
        output.U16(value);
        Budget(output);
    }
    private static global::System.UInt16 ReadUInt16(ref ByteReader input)
    {
        return input.U16();
    }
    private static void Write(ByteWriter output, global::System.UInt32 value)
    {
        output.U32(value);
        Budget(output);
    }
    private static global::System.UInt32 ReadUInt32(ref ByteReader input)
    {
        return input.U32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.Int16>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.Int16> ReadOwnedListInt16(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.Int16[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadInt16(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.Byte>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.Byte> ReadOwnedListByte(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.Byte[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadByte(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::System.Byte value)
    {
        output.U8(value);
        Budget(output);
    }
    private static global::System.Byte ReadByte(ref ByteReader input)
    {
        return input.U8();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Session.CommandActor? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Participant);
        Write(output, value.Civilization);
        Write(output, value.Controller);
        Write(output, value.Access);
        Write(output, value.Source);
        Budget(output);
    }
    private static global::OpenCiv2.Session.CommandActor ReadCommandActor(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadParticipantId(ref input);
        var field1 = ReadCivilizationSlot(ref input);
        var field2 = ReadNullableControllerId(ref input);
        var field3 = ReadAccessClass(ref input);
        var field4 = ReadNullableConnectionId(ref input);
        return new global::OpenCiv2.Session.CommandActor(field0, field1, field2, field3, field4);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandRequest? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Name));
        Write(output, Required(value.Arguments));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandRequest ReadCommandRequest(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadString(ref input));
        var field1 = Required(ReadOwnedListNamedValue(ref input));
        return new global::OpenCiv2.Contracts.CommandRequest(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandDescriptor? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Version);
        Write(output, Required(value.Name));
        Write(output, Required(value.Help));
        Write(output, value.Access);
        Write(output, Required(value.Arguments));
        Write(output, Required(value.Result));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandDescriptor ReadCommandDescriptor(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt32(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = Required(ReadString(ref input));
        var field3 = ReadAccessClass(ref input);
        var field4 = Required(ReadOwnedListValueSchema(ref input));
        var field5 = Required(ReadOwnedListValueSchema(ref input));
        return new global::OpenCiv2.Contracts.CommandDescriptor(field0, field1, field2, field3, field4, field5);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandCorrelation value)
    {
        Write(output, value.Runtime);
        Write(output, value.Session);
        Write(output, value.Command);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandCorrelation ReadCommandCorrelation(ref ByteReader input)
    {
        var field0 = ReadRuntimeId(ref input);
        var field1 = ReadSessionId(ref input);
        var field2 = ReadCommandId(ref input);
        return new global::OpenCiv2.Contracts.CommandCorrelation(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandStatus value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandStatus ReadCommandStatus(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.CommandStatus)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.NamedValue>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.NamedValue> ReadOwnedListNamedValue(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.NamedValue[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadNamedValue(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.Interaction? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Id);
        Write(output, value.Recipient);
        Write(output, value.Observer);
        Write(output, Required(value.Spec));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.Interaction ReadInteraction(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInteractionId(ref input);
        var field1 = ReadParticipantId(ref input);
        var field2 = ReadCivilizationSlot(ref input);
        var field3 = Required(ReadInteractionSpec(ref input));
        return new global::OpenCiv2.Contracts.Interaction(field0, field1, field2, field3);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.Effect>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.Effect> ReadOwnedListEffect(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.Effect[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadEffect(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.CommandId value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Base.CommandId ReadCommandId(ref ByteReader input)
    {
        var field0 = ReadUInt64(ref input);
        return new global::OpenCiv2.Base.CommandId(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Session.PlayerNoticeState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Next);
        Write(output, value.Omitted);
        Write(output, Required(value.Items));
        Budget(output);
    }
    private static global::OpenCiv2.Session.PlayerNoticeState ReadPlayerNoticeState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt64(ref input);
        var field1 = ReadUInt64(ref input);
        var field2 = Required(ReadOwnedListPlayerNotice(ref input));
        return new global::OpenCiv2.Session.PlayerNoticeState(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityTarget value)
    {
        Write(output, value.Slot);
        Write(output, value.Token);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityTarget ReadCityTarget(ref ByteReader input)
    {
        var field0 = ReadCitySlot(ref input);
        var field1 = ReadCityToken(ref input);
        return new global::OpenCiv2.Contracts.CityTarget(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.PreparedCityReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Observation));
        Write(output, Required(value.City));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.PreparedCityReport ReadPreparedCityReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadLiveObservation(ref input));
        var field1 = Required(ReadCityManagementReport(ref input));
        return new global::OpenCiv2.Contracts.PreparedCityReport(field0, field1);
    }
    private static void Write(ByteWriter output, global::System.ValueTuple<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Contracts.AdvisorKind> value)
    {
        Write(output, value.Item1);
        Write(output, value.Item2);
        Budget(output);
    }
    private static global::System.ValueTuple<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Contracts.AdvisorKind> ReadValueTupleCivilizationSlotAdvisorKind(ref ByteReader input)
    {
        var field0 = ReadCivilizationSlot(ref input);
        var field1 = ReadAdvisorKind(ref input);
        return new global::System.ValueTuple<OpenCiv2.Contracts.CivilizationSlot, OpenCiv2.Contracts.AdvisorKind>(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.PreparedAdvisorReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Observation));
        Write(output, Required(value.Report));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.PreparedAdvisorReport ReadPreparedAdvisorReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadLiveObservation(ref input));
        var field1 = Required(ReadAdvisorReport(ref input));
        return new global::OpenCiv2.Contracts.PreparedAdvisorReport(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.SavedRectangle? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Left);
        Write(output, value.Top);
        Write(output, value.Right);
        Write(output, value.Bottom);
        Budget(output);
    }
    private static global::OpenCiv2.Formats.SavedRectangle ReadSavedRectangle(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt16(ref input);
        var field1 = ReadInt16(ref input);
        var field2 = ReadInt16(ref input);
        var field3 = ReadInt16(ref input);
        return new global::OpenCiv2.Formats.SavedRectangle() { Left = field0, Top = field1, Right = field2, Bottom = field3 };
    }
    private static void Write(ByteWriter output, global::System.SByte value)
    {
        output.I8(value);
        Budget(output);
    }
    private static global::System.SByte ReadSByte(ref ByteReader input)
    {
        return input.I8();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.StoredCivilization? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Flags);
        Write(output, value.Gold);
        Write(output, value.Tribe);
        Write(output, value.ResearchProgress);
        Write(output, value.Researching);
        Write(output, value.CapitalX);
        Write(output, value.LastCityTurn);
        Write(output, value.NumAdvances);
        Write(output, value.FutureTechs);
        Write(output, value.ResearchCostAdvances);
        Write(output, value.ScienceRate);
        Write(output, value.TaxRate);
        Write(output, value.Government);
        Write(output, value.DiploRandom);
        Write(output, Required(value.WondersByGroup));
        Write(output, value.Retained1b);
        Write(output, value.SubversionCount);
        Write(output, value.Reputation);
        Write(output, value.DiploRequestCount);
        Write(output, Required(value.Treaties));
        Write(output, Required(value.Attitude));
        Write(output, Required(value.ReputationCredit));
        Write(output, Required(value.AggressionCounter));
        Write(output, Required(value.Advances));
        Write(output, value.Retained65);
        Write(output, value.MilitaryCount);
        Write(output, value.CityCount);
        Write(output, value.ShipCount);
        Write(output, value.TotalCitySize);
        Write(output, value.MilitaryStrength);
        Write(output, value.TotalAttack);
        Write(output, value.PopulationMilestone);
        Write(output, Required(value.AdvanceSource));
        Write(output, Required(value.UnitsActive));
        Write(output, Required(value.UnitsLost));
        Write(output, Required(value.UnitsInProduction));
        Write(output, Required(value.ContinentMilitary));
        Write(output, Required(value.ContinentAttack));
        Write(output, Required(value.ContinentCities));
        Write(output, Required(value.ContinentCitySize));
        Write(output, Required(value.ContinentTradeUnits));
        Write(output, Required(value.ContinentFlags));
        Write(output, Required(value.ContinentPolicy));
        Write(output, value.BestShieldSurplus);
        Write(output, Required(value.GovernmentScore));
        Write(output, Required(value.LastContactTurn));
        Write(output, value.LeaderPortrait);
        Write(output, Required(value.ThroneRoom));
        Write(output, value.Retained3fd);
        Write(output, value.ThroneRoomUpgrades);
        Write(output, value.SpaceshipFlags);
        Write(output, value.Retained401);
        Write(output, value.SpaceshipArrivalYear);
        Write(output, value.SpaceshipLaunchYear);
        Write(output, value.SpaceshipPopulation);
        Write(output, Required(value.SpaceshipParts));
        Write(output, Required(value.Goals));
        Write(output, Required(value.StandingGoals));
        Budget(output);
    }
    private static global::OpenCiv2.Formats.StoredCivilization ReadStoredCivilization(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt16(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = ReadInt16(ref input);
        var field3 = ReadInt16(ref input);
        var field4 = ReadInt16(ref input);
        var field5 = ReadInt16(ref input);
        var field6 = ReadInt16(ref input);
        var field7 = ReadByte(ref input);
        var field8 = ReadByte(ref input);
        var field9 = ReadByte(ref input);
        var field10 = ReadByte(ref input);
        var field11 = ReadByte(ref input);
        var field12 = ReadByte(ref input);
        var field13 = ReadByte(ref input);
        var field14 = Required(ReadOwnedListByte(ref input));
        var field15 = ReadByte(ref input);
        var field16 = ReadInt16(ref input);
        var field17 = ReadByte(ref input);
        var field18 = ReadSByte(ref input);
        var field19 = Required(ReadOwnedListUInt32(ref input));
        var field20 = Required(ReadOwnedListByte(ref input));
        var field21 = Required(ReadOwnedListSByte(ref input));
        var field22 = Required(ReadOwnedListByte(ref input));
        var field23 = Required(ReadOwnedListByte(ref input));
        var field24 = ReadByte(ref input);
        var field25 = ReadInt16(ref input);
        var field26 = ReadInt16(ref input);
        var field27 = ReadInt16(ref input);
        var field28 = ReadInt16(ref input);
        var field29 = ReadUInt16(ref input);
        var field30 = ReadInt16(ref input);
        var field31 = ReadInt16(ref input);
        var field32 = Required(ReadOwnedListByte(ref input));
        var field33 = Required(ReadOwnedListByte(ref input));
        var field34 = Required(ReadOwnedListByte(ref input));
        var field35 = Required(ReadOwnedListByte(ref input));
        var field36 = Required(ReadOwnedListUInt16(ref input));
        var field37 = Required(ReadOwnedListUInt16(ref input));
        var field38 = Required(ReadOwnedListByte(ref input));
        var field39 = Required(ReadOwnedListByte(ref input));
        var field40 = Required(ReadOwnedListByte(ref input));
        var field41 = Required(ReadOwnedListByte(ref input));
        var field42 = Required(ReadOwnedListByte(ref input));
        var field43 = ReadInt16(ref input);
        var field44 = Required(ReadOwnedListInt16(ref input));
        var field45 = Required(ReadOwnedListInt16(ref input));
        var field46 = ReadByte(ref input);
        var field47 = Required(ReadOwnedListByte(ref input));
        var field48 = ReadByte(ref input);
        var field49 = ReadInt16(ref input);
        var field50 = ReadByte(ref input);
        var field51 = ReadByte(ref input);
        var field52 = ReadInt16(ref input);
        var field53 = ReadInt16(ref input);
        var field54 = ReadInt16(ref input);
        var field55 = Required(ReadOwnedListInt16(ref input));
        var field56 = Required(ReadOwnedListCivilizationGoal(ref input));
        var field57 = Required(ReadOwnedListCivilizationGoal(ref input));
        return new global::OpenCiv2.Formats.StoredCivilization() { Flags = field0, Gold = field1, Tribe = field2, ResearchProgress = field3, Researching = field4, CapitalX = field5, LastCityTurn = field6, NumAdvances = field7, FutureTechs = field8, ResearchCostAdvances = field9, ScienceRate = field10, TaxRate = field11, Government = field12, DiploRandom = field13, WondersByGroup = field14, Retained1b = field15, SubversionCount = field16, Reputation = field17, DiploRequestCount = field18, Treaties = field19, Attitude = field20, ReputationCredit = field21, AggressionCounter = field22, Advances = field23, Retained65 = field24, MilitaryCount = field25, CityCount = field26, ShipCount = field27, TotalCitySize = field28, MilitaryStrength = field29, TotalAttack = field30, PopulationMilestone = field31, AdvanceSource = field32, UnitsActive = field33, UnitsLost = field34, UnitsInProduction = field35, ContinentMilitary = field36, ContinentAttack = field37, ContinentCities = field38, ContinentCitySize = field39, ContinentTradeUnits = field40, ContinentFlags = field41, ContinentPolicy = field42, BestShieldSurplus = field43, GovernmentScore = field44, LastContactTurn = field45, LeaderPortrait = field46, ThroneRoom = field47, Retained3fd = field48, ThroneRoomUpgrades = field49, SpaceshipFlags = field50, Retained401 = field51, SpaceshipArrivalYear = field52, SpaceshipLaunchYear = field53, SpaceshipPopulation = field54, SpaceshipParts = field55, Goals = field56, StandingGoals = field57 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Base.OwnedList<System.Byte>>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Base.OwnedList<System.Byte>> ReadOwnedListOwnedListByte(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Base.OwnedList<System.Byte>[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadOwnedListByte(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.UnitToken, OpenCiv2.Formats.StoredUnit> value)
    {
        Write(output, value.Key);
        Write(output, value.Value);
        Budget(output);
    }
    private static global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.UnitToken, OpenCiv2.Formats.StoredUnit> ReadKeyValuePairUnitTokenStoredUnit(ref ByteReader input)
    {
        var field0 = ReadUnitToken(ref input);
        var field1 = ReadStoredUnit(ref input);
        return new global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.UnitToken, OpenCiv2.Formats.StoredUnit>(field0, field1);
    }
    private static void Write(ByteWriter output, global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityToken, OpenCiv2.Formats.StoredCity> value)
    {
        Write(output, value.Key);
        Write(output, value.Value);
        Budget(output);
    }
    private static global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityToken, OpenCiv2.Formats.StoredCity> ReadKeyValuePairCityTokenStoredCity(ref ByteReader input)
    {
        var field0 = ReadCityToken(ref input);
        var field1 = ReadStoredCity(ref input);
        return new global::System.Collections.Generic.KeyValuePair<OpenCiv2.Contracts.CityToken, OpenCiv2.Formats.StoredCity>(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Formats.StoredTile>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Formats.StoredTile> ReadOwnedListStoredTile(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Formats.StoredTile[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadStoredTile(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.StoredTile value)
    {
        Write(output, value.Terrain);
        Write(output, value.TerrainFlags);
        Write(output, value.Features);
        Write(output, value.Claimant);
        Write(output, value.RadiusOther);
        Write(output, value.Region);
        Write(output, value.Revelation);
        Write(output, value.Fertility);
        Write(output, value.Owner);
        Budget(output);
    }
    private static global::OpenCiv2.Formats.StoredTile ReadStoredTile(ref ByteReader input)
    {
        var field0 = ReadTerrain(ref input);
        var field1 = ReadByte(ref input);
        var field2 = ReadByte(ref input);
        var field3 = ReadByte(ref input);
        var field4 = ReadByte(ref input);
        var field5 = ReadByte(ref input);
        var field6 = ReadByte(ref input);
        var field7 = ReadByte(ref input);
        var field8 = ReadNullableByte(ref input);
        return new global::OpenCiv2.Formats.StoredTile() { Terrain = field0, TerrainFlags = field1, Features = field2, Claimant = field3, RadiusOther = field4, Region = field5, Revelation = field6, Fertility = field7, Owner = field8 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.EventRecord? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Triggers);
        Write(output, value.Actions);
        Write(output, value.UnitName);
        Write(output, value.UnitType);
        Write(output, value.CityName);
        Write(output, value.WhoName);
        Write(output, value.WhoCiv);
        Write(output, value.TalkerType);
        Write(output, value.WhomName);
        Write(output, value.WhomCiv);
        Write(output, value.ListenerType);
        Write(output, value.Turn);
        Write(output, value.Denominator);
        Write(output, value.Technology);
        Write(output, Required(value.Text));
        Write(output, value.MoveOwnerName);
        Write(output, value.MoveOwnerCiv);
        Write(output, value.MoveUnitName);
        Write(output, value.MoveUnitType);
        Write(output, value.MoveCount);
        Write(output, Required(value.MoveRectangle));
        Write(output, value.MoveX);
        Write(output, value.MoveY);
        Write(output, value.AggressionWhomName);
        Write(output, value.AggressionWhomCiv);
        Write(output, value.AggressionWhoName);
        Write(output, value.AggressionWhoCiv);
        Write(output, value.CreateOwnerName);
        Write(output, value.CreateOwnerCiv);
        Write(output, value.CreateUnitName);
        Write(output, value.CreateUnitType);
        Write(output, Required(value.CreateLocations));
        Write(output, value.CreateLocationCount);
        Write(output, value.CreateVeteran);
        Write(output, value.CreateHomecity);
        Write(output, value.AuxiliaryCivName);
        Write(output, value.AuxiliaryScalar);
        Write(output, value.AuxiliaryUnitName);
        Write(output, Required(value.Retained));
        Write(output, value.MoneyReceiverName);
        Write(output, value.MoneyReceiverCiv);
        Write(output, value.MoneyAmount);
        Write(output, value.NegotiationFlag);
        Write(output, value.WaveFile);
        Write(output, value.CdTrack);
        Write(output, value.TerrainType);
        Write(output, Required(value.TerrainRectangle));
        Write(output, value.DestroyCiv);
        Write(output, value.GiveTech);
        Write(output, value.GiveTechCiv);
        Budget(output);
    }
    private static global::OpenCiv2.Formats.EventRecord ReadEventRecord(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt32(ref input);
        var field1 = ReadUInt32(ref input);
        var field2 = ReadUInt32(ref input);
        var field3 = ReadInt32(ref input);
        var field4 = ReadUInt32(ref input);
        var field5 = ReadUInt32(ref input);
        var field6 = ReadInt32(ref input);
        var field7 = ReadInt32(ref input);
        var field8 = ReadUInt32(ref input);
        var field9 = ReadInt32(ref input);
        var field10 = ReadInt32(ref input);
        var field11 = ReadInt32(ref input);
        var field12 = ReadInt32(ref input);
        var field13 = ReadInt32(ref input);
        var field14 = Required(ReadOwnedListUInt32(ref input));
        var field15 = ReadUInt32(ref input);
        var field16 = ReadInt32(ref input);
        var field17 = ReadUInt32(ref input);
        var field18 = ReadInt32(ref input);
        var field19 = ReadInt32(ref input);
        var field20 = Required(ReadOwnedListInt32(ref input));
        var field21 = ReadInt32(ref input);
        var field22 = ReadInt32(ref input);
        var field23 = ReadUInt32(ref input);
        var field24 = ReadInt32(ref input);
        var field25 = ReadUInt32(ref input);
        var field26 = ReadInt32(ref input);
        var field27 = ReadUInt32(ref input);
        var field28 = ReadInt32(ref input);
        var field29 = ReadUInt32(ref input);
        var field30 = ReadInt32(ref input);
        var field31 = Required(ReadOwnedListInt32(ref input));
        var field32 = ReadInt32(ref input);
        var field33 = ReadInt32(ref input);
        var field34 = ReadUInt32(ref input);
        var field35 = ReadUInt32(ref input);
        var field36 = ReadInt32(ref input);
        var field37 = ReadUInt32(ref input);
        var field38 = Required(ReadOwnedListByte(ref input));
        var field39 = ReadUInt32(ref input);
        var field40 = ReadInt32(ref input);
        var field41 = ReadInt32(ref input);
        var field42 = ReadInt32(ref input);
        var field43 = ReadUInt32(ref input);
        var field44 = ReadInt32(ref input);
        var field45 = ReadInt32(ref input);
        var field46 = Required(ReadOwnedListInt32(ref input));
        var field47 = ReadInt32(ref input);
        var field48 = ReadInt32(ref input);
        var field49 = ReadInt32(ref input);
        return new global::OpenCiv2.Formats.EventRecord() { Triggers = field0, Actions = field1, UnitName = field2, UnitType = field3, CityName = field4, WhoName = field5, WhoCiv = field6, TalkerType = field7, WhomName = field8, WhomCiv = field9, ListenerType = field10, Turn = field11, Denominator = field12, Technology = field13, Text = field14, MoveOwnerName = field15, MoveOwnerCiv = field16, MoveUnitName = field17, MoveUnitType = field18, MoveCount = field19, MoveRectangle = field20, MoveX = field21, MoveY = field22, AggressionWhomName = field23, AggressionWhomCiv = field24, AggressionWhoName = field25, AggressionWhoCiv = field26, CreateOwnerName = field27, CreateOwnerCiv = field28, CreateUnitName = field29, CreateUnitType = field30, CreateLocations = field31, CreateLocationCount = field32, CreateVeteran = field33, CreateHomecity = field34, AuxiliaryCivName = field35, AuxiliaryScalar = field36, AuxiliaryUnitName = field37, Retained = field38, MoneyReceiverName = field39, MoneyReceiverCiv = field40, MoneyAmount = field41, NegotiationFlag = field42, WaveFile = field43, CdTrack = field44, TerrainType = field45, TerrainRectangle = field46, DestroyCiv = field47, GiveTech = field48, GiveTechCiv = field49 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.HumanMovementView value)
    {
        Write(output, value.Cursor);
        Write(output, value.SelectedCity);
        Budget(output);
    }
    private static global::OpenCiv2.Core.HumanMovementView ReadHumanMovementView(ref ByteReader input)
    {
        var field0 = ReadMapPoint(ref input);
        var field1 = ReadNullableCitySlot(ref input);
        return new global::OpenCiv2.Core.HumanMovementView(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.ActiveUnitInputState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Actor);
        Write(output, value.Bound);
        Write(output, value.Iteration);
        Write(output, value.AutomatedIterations);
        Write(output, value.Observer);
        Write(output, value.StopRequested);
        Write(output, Required(value.PresentationFailures));
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.ActiveUnitInputState ReadActiveUnitInputState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUnitSlot(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        var field4 = ReadInt32(ref input);
        var field5 = ReadBoolean(ref input);
        var field6 = Required(ReadOwnedListString(ref input));
        return new global::OpenCiv2.Core.Units.ActiveUnitInputState(field0, field1, field2, field3, field4, field5, field6);
    }
    private static void Write(ByteWriter output, global::System.Nullable<OpenCiv2.Base.ControllerId> value)
    {
        Flag(output, value.HasValue);
        if (value.HasValue)
        { Write(output, value.Value); }
        Budget(output);
    }
    private static global::System.Nullable<OpenCiv2.Base.ControllerId> ReadNullableControllerId(ref ByteReader input)
    {
        return Flag(ref input) ? ReadControllerId(ref input) : null;
    }
    private static void Write(ByteWriter output, global::System.Nullable<OpenCiv2.Base.ConnectionId> value)
    {
        Flag(output, value.HasValue);
        if (value.HasValue)
        { Write(output, value.Value); }
        Budget(output);
    }
    private static global::System.Nullable<OpenCiv2.Base.ConnectionId> ReadNullableConnectionId(ref ByteReader input)
    {
        return Flag(ref input) ? ReadConnectionId(ref input) : null;
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.ValueSchema>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.ValueSchema> ReadOwnedListValueSchema(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.ValueSchema[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadValueSchema(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.NamedValue? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Name));
        Write(output, Required(value.Value));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.NamedValue ReadNamedValue(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadString(ref input));
        var field1 = Required(ReadCommandValue(ref input));
        return new global::OpenCiv2.Contracts.NamedValue(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.InteractionId value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Base.InteractionId ReadInteractionId(ref ByteReader input)
    {
        var field0 = ReadUInt64(ref input);
        return new global::OpenCiv2.Base.InteractionId(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.InteractionSpec? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        if (value.Ending is not null || value.SpaceshipLaunch is not null)
        { throw new InvalidDataException("Ending and launch interactions do not support checkpoint restoration"); }
        Write(output, Required(value.Prompt));
        Write(output, value.Recipient);
        Write(output, value.Target);
        Write(output, Required(value.Choices));
        Write(output, value.Deadline);
        Write(output, value.DefaultChoice);
        Write(output, value.Cancellable);
        Write(output, Required(value.Options));
        Write(output, value.PowerHistory);
        Write(output, value.CityReport);
        Write(output, value.TextInput);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.InteractionSpec ReadInteractionSpec(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadString(ref input));
        var field1 = ReadNullableParticipantId(ref input);
        var field2 = ReadCommandValue(ref input);
        var field3 = Required(ReadOwnedListInt32(ref input));
        var field4 = ReadNullableUInt64(ref input);
        var field5 = ReadNullableInt32(ref input);
        var field6 = ReadBoolean(ref input);
        var field7 = Required(ReadOwnedListInteractionOption(ref input));
        var field8 = ReadPowerHistoryReport(ref input);
        var field9 = ReadCityManagementReport(ref input);
        var field10 = ReadInteractionTextInput(ref input);
        return new global::OpenCiv2.Contracts.InteractionSpec(field0, field1, field2, field3, field4, field5, field6) { Options = field7, PowerHistory = field8, CityReport = field9, TextInput = field10 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.Effect? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Index);
        Write(output, Required(value.Name));
        Write(output, Required(value.Values));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.Effect ReadEffect(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt64(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = Required(ReadOwnedListNamedValue(ref input));
        return new global::OpenCiv2.Contracts.Effect(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.PlayerNotice>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.PlayerNotice> ReadOwnedListPlayerNotice(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.PlayerNotice[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadPlayerNotice(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CitySlot value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CitySlot ReadCitySlot(ref ByteReader input)
    {
        var field0 = ReadUInt16(ref input);
        return new global::OpenCiv2.Contracts.CitySlot(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityToken value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityToken ReadCityToken(ref ByteReader input)
    {
        var field0 = ReadUInt32(ref input);
        return new global::OpenCiv2.Contracts.CityToken(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.LiveObservation? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Runtime);
        Write(output, value.Session);
        Write(output, value.Revision);
        Write(output, value.Observer);
        Write(output, value.Provenance);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.LiveObservation ReadLiveObservation(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadRuntimeId(ref input);
        var field1 = ReadSessionId(ref input);
        var field2 = ReadUInt64(ref input);
        var field3 = ReadCivilizationSlot(ref input);
        var field4 = ReadLiveProvenance(ref input);
        return new global::OpenCiv2.Contracts.LiveObservation(field0, field1, field2, field3, field4);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityManagementReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.City);
        Write(output, value.Owner);
        Write(output, Required(value.Name));
        Write(output, value.Position);
        Write(output, value.Size);
        Write(output, value.FoodStock);
        Write(output, value.Disorder);
        Write(output, value.Celebrating);
        Write(output, value.ImprovementSold);
        Write(output, Required(value.Resources));
        Write(output, Required(value.Rates));
        Write(output, Required(value.Citizens));
        Write(output, Required(value.Production));
        Write(output, Required(value.Tiles));
        Write(output, Required(value.Facilities));
        Write(output, Required(value.PresentUnits));
        Write(output, Required(value.SupportedUnits));
        Write(output, Required(value.Routes));
        Write(output, Required(value.Supplies));
        Write(output, Required(value.Demands));
        Write(output, Required(value.CommodityNames));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityManagementReport ReadCityManagementReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadCityTarget(ref input);
        var field1 = ReadCivilizationSlot(ref input);
        var field2 = Required(ReadString(ref input));
        var field3 = ReadMapPoint(ref input);
        var field4 = ReadInt32(ref input);
        var field5 = ReadInt32(ref input);
        var field6 = ReadBoolean(ref input);
        var field7 = ReadBoolean(ref input);
        var field8 = ReadBoolean(ref input);
        var field9 = Required(ReadCityResourceInfo(ref input));
        var field10 = Required(ReadPlayRates(ref input));
        var field11 = Required(ReadCityCitizenInfo(ref input));
        var field12 = Required(ReadCityProductionInfo(ref input));
        var field13 = Required(ReadOwnedListCityTileInfo(ref input));
        var field14 = Required(ReadOwnedListCityFacilityInfo(ref input));
        var field15 = Required(ReadOwnedListCityUnitInfo(ref input));
        var field16 = Required(ReadOwnedListCitySupportedUnitInfo(ref input));
        var field17 = Required(ReadOwnedListCityRouteInfo(ref input));
        var field18 = Required(ReadOwnedListInt32(ref input));
        var field19 = Required(ReadOwnedListInt32(ref input));
        var field20 = Required(ReadOwnedListString(ref input));
        return new global::OpenCiv2.Contracts.CityManagementReport(field0, field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14, field15, field16, field17, field18, field19) { CommodityNames = field20 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.AdvisorKind value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.AdvisorKind ReadAdvisorKind(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.AdvisorKind)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.AdvisorReport? value)
    {
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Contracts.CityAttitudesReport item:
                output.U8(1);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.CityStatusReport item:
                output.U8(2);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.DemographicsReport item:
                output.U8(3);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.MilitaryLossReport item:
                output.U8(4);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.MilitaryReport item:
                output.U8(5);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.ScienceAdvisorReport item:
                output.U8(6);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.TopCitiesReport item:
                output.U8(7);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.TradeAdvisorReport item:
                output.U8(8);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.CasualtyReport item:
                output.U8(10);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.WondersReport item:
                output.U8(9);
                Write(output, item);
                break;
            default:
                throw new InvalidDataException("Unknown native owner value alternative");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.AdvisorReport ReadAdvisorReport(ref ByteReader input)
    {
        return input.U8() switch
        {
            0 => null!,
            1 => Required(ReadCityAttitudesReport(ref input)),
            2 => Required(ReadCityStatusReport(ref input)),
            3 => Required(ReadDemographicsReport(ref input)),
            4 => Required(ReadMilitaryLossReport(ref input)),
            5 => Required(ReadMilitaryReport(ref input)),
            6 => Required(ReadScienceAdvisorReport(ref input)),
            7 => Required(ReadTopCitiesReport(ref input)),
            8 => Required(ReadTradeAdvisorReport(ref input)),
            9 => Required(ReadWondersReport(ref input)),
            10 => Required(ReadCasualtyReport(ref input)),
            _ => throw new InvalidDataException("Invalid native owner value tag")
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.UInt32>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.UInt32> ReadOwnedListUInt32(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.UInt32[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadUInt32(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.SByte>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.SByte> ReadOwnedListSByte(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.SByte[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadSByte(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.UInt16>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.UInt16> ReadOwnedListUInt16(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.UInt16[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadUInt16(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Core.CivilizationGoal>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Core.CivilizationGoal> ReadOwnedListCivilizationGoal(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Core.CivilizationGoal[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadCivilizationGoal(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitToken value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitToken ReadUnitToken(ref ByteReader input)
    {
        var field0 = ReadUInt32(ref input);
        return new global::OpenCiv2.Contracts.UnitToken(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.StoredUnit? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.X);
        Write(output, value.Y);
        Write(output, value.Flags);
        Write(output, value.Type);
        Write(output, value.Owner);
        Write(output, value.MovesUsed);
        Write(output, value.Visibility);
        Write(output, value.Damage);
        Write(output, value.LastDirection);
        Write(output, value.AiTask);
        Write(output, value.Counter);
        Write(output, value.AuxiliaryTimer);
        Write(output, value.Orders);
        Write(output, value.Home);
        Write(output, value.RetainedByte);
        Write(output, value.DestinationX);
        Write(output, value.DestinationY);
        Write(output, value.Previous);
        Write(output, value.Next);
        Write(output, value.Token);
        Write(output, value.RetainedWord);
        Budget(output);
    }
    private static global::OpenCiv2.Formats.StoredUnit ReadStoredUnit(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt16(ref input);
        var field1 = ReadInt16(ref input);
        var field2 = ReadUInt16(ref input);
        var field3 = ReadUnitType(ref input);
        var field4 = ReadCivilizationSlot(ref input);
        var field5 = ReadByte(ref input);
        var field6 = ReadByte(ref input);
        var field7 = ReadByte(ref input);
        var field8 = ReadByte(ref input);
        var field9 = ReadByte(ref input);
        var field10 = ReadByte(ref input);
        var field11 = ReadByte(ref input);
        var field12 = ReadUnitOrder(ref input);
        var field13 = ReadNullableCitySlot(ref input);
        var field14 = ReadByte(ref input);
        var field15 = ReadInt16(ref input);
        var field16 = ReadInt16(ref input);
        var field17 = ReadInt16(ref input);
        var field18 = ReadInt16(ref input);
        var field19 = ReadUnitToken(ref input);
        var field20 = ReadUInt16(ref input);
        return new global::OpenCiv2.Formats.StoredUnit() { X = field0, Y = field1, Flags = field2, Type = field3, Owner = field4, MovesUsed = field5, Visibility = field6, Damage = field7, LastDirection = field8, AiTask = field9, Counter = field10, AuxiliaryTimer = field11, Orders = field12, Home = field13, RetainedByte = field14, DestinationX = field15, DestinationY = field16, Previous = field17, Next = field18, Token = field19, RetainedWord = field20 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Formats.StoredCity? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.X);
        Write(output, value.Y);
        Write(output, value.Flags);
        Write(output, value.Owner);
        Write(output, value.Size);
        Write(output, value.Founder);
        Write(output, value.TurnsCaptured);
        Write(output, value.KnownTo);
        Write(output, Required(value.RememberedSize));
        Write(output, value.RetainedByte);
        Write(output, value.SpecialistKinds);
        Write(output, value.FoodBox);
        Write(output, value.ShieldBox);
        Write(output, value.BaseTrade);
        Write(output, Required(value.Name));
        Write(output, value.WorkedTiles);
        Write(output, Required(value.Improvements));
        Write(output, value.Production);
        Write(output, value.RouteCount);
        Write(output, Required(value.Supplies));
        Write(output, Required(value.Demands));
        Write(output, Required(value.RouteGoods));
        Write(output, Required(value.RoutePartners));
        Write(output, value.Science);
        Write(output, value.Tax);
        Write(output, value.Trade);
        Write(output, value.TotalFood);
        Write(output, value.TotalShields);
        Write(output, value.Happy);
        Write(output, value.Unhappy);
        Write(output, value.Token);
        Budget(output);
    }
    private static global::OpenCiv2.Formats.StoredCity ReadStoredCity(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt16(ref input);
        var field1 = ReadInt16(ref input);
        var field2 = ReadUInt32(ref input);
        var field3 = ReadCivilizationSlot(ref input);
        var field4 = ReadSByte(ref input);
        var field5 = ReadCivilizationSlot(ref input);
        var field6 = ReadByte(ref input);
        var field7 = ReadByte(ref input);
        var field8 = Required(ReadOwnedListByte(ref input));
        var field9 = ReadByte(ref input);
        var field10 = ReadUInt32(ref input);
        var field11 = ReadInt16(ref input);
        var field12 = ReadInt16(ref input);
        var field13 = ReadInt16(ref input);
        var field14 = Required(ReadOwnedListByte(ref input));
        var field15 = ReadUInt32(ref input);
        var field16 = Required(ReadOwnedListByte(ref input));
        var field17 = ReadSByte(ref input);
        var field18 = ReadByte(ref input);
        var field19 = Required(ReadOwnedListSByte(ref input));
        var field20 = Required(ReadOwnedListSByte(ref input));
        var field21 = Required(ReadOwnedListSByte(ref input));
        var field22 = Required(ReadOwnedListInt16(ref input));
        var field23 = ReadInt16(ref input);
        var field24 = ReadInt16(ref input);
        var field25 = ReadInt16(ref input);
        var field26 = ReadByte(ref input);
        var field27 = ReadByte(ref input);
        var field28 = ReadByte(ref input);
        var field29 = ReadByte(ref input);
        var field30 = ReadCityToken(ref input);
        return new global::OpenCiv2.Formats.StoredCity() { X = field0, Y = field1, Flags = field2, Owner = field3, Size = field4, Founder = field5, TurnsCaptured = field6, KnownTo = field7, RememberedSize = field8, RetainedByte = field9, SpecialistKinds = field10, FoodBox = field11, ShieldBox = field12, BaseTrade = field13, Name = field14, WorkedTiles = field15, Improvements = field16, Production = field17, RouteCount = field18, Supplies = field19, Demands = field20, RouteGoods = field21, RoutePartners = field22, Science = field23, Tax = field24, Trade = field25, TotalFood = field26, TotalShields = field27, Happy = field28, Unhappy = field29, Token = field30 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Terrain value)
    {
        Write(output, (global::System.Byte)value);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Terrain ReadTerrain(ref ByteReader input)
    {
        return (global::OpenCiv2.Core.Terrain)ReadByte(ref input);
    }
    private static void Write(ByteWriter output, global::System.Nullable<System.Byte> value)
    {
        Flag(output, value.HasValue);
        if (value.HasValue)
        { Write(output, value.Value); }
        Budget(output);
    }
    private static global::System.Nullable<System.Byte> ReadNullableByte(ref ByteReader input)
    {
        return Flag(ref input) ? ReadByte(ref input) : null;
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<System.Int32>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<System.Int32> ReadOwnedListInt32(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::System.Int32[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadInt32(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::System.Nullable<OpenCiv2.Contracts.CitySlot> value)
    {
        Flag(output, value.HasValue);
        if (value.HasValue)
        { Write(output, value.Value); }
        Budget(output);
    }
    private static global::System.Nullable<OpenCiv2.Contracts.CitySlot> ReadNullableCitySlot(ref ByteReader input)
    {
        return Flag(ref input) ? ReadCitySlot(ref input) : null;
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitSlot value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitSlot ReadUnitSlot(ref ByteReader input)
    {
        var field0 = ReadUInt16(ref input);
        return new global::OpenCiv2.Contracts.UnitSlot(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.ConnectionId value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Base.ConnectionId ReadConnectionId(ref ByteReader input)
    {
        var field0 = ReadUInt16(ref input);
        return new global::OpenCiv2.Base.ConnectionId(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.ValueSchema? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Name));
        Write(output, value.Kind);
        Write(output, value.Required);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.ValueSchema ReadValueSchema(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadString(ref input));
        var field1 = ReadValueKind(ref input);
        var field2 = ReadBoolean(ref input);
        return new global::OpenCiv2.Contracts.ValueSchema(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandValue? value)
    {
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Contracts.CommandValue.Boolean item:
                output.U8(1);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.CommandValue.City item:
                output.U8(2);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.CommandValue.Civilization item:
                output.U8(3);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.CommandValue.Integer item:
                output.U8(4);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.CommandValue.Text item:
                output.U8(5);
                Write(output, item);
                break;
            case global::OpenCiv2.Contracts.CommandValue.Unit item:
                output.U8(6);
                Write(output, item);
                break;
            default:
                throw new InvalidDataException("Unknown native owner value alternative");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandValue ReadCommandValue(ref ByteReader input)
    {
        return input.U8() switch
        {
            0 => null!,
            1 => Required(ReadCommandValueBoolean(ref input)),
            2 => Required(ReadCommandValueCity(ref input)),
            3 => Required(ReadCommandValueCivilization(ref input)),
            4 => Required(ReadCommandValueInteger(ref input)),
            5 => Required(ReadCommandValueText(ref input)),
            6 => Required(ReadCommandValueUnit(ref input)),
            _ => throw new InvalidDataException("Invalid native owner value tag")
        };
    }
    private static void Write(ByteWriter output, global::System.Nullable<OpenCiv2.Base.ParticipantId> value)
    {
        Flag(output, value.HasValue);
        if (value.HasValue)
        { Write(output, value.Value); }
        Budget(output);
    }
    private static global::System.Nullable<OpenCiv2.Base.ParticipantId> ReadNullableParticipantId(ref ByteReader input)
    {
        return Flag(ref input) ? ReadParticipantId(ref input) : null;
    }
    private static void Write(ByteWriter output, global::System.Nullable<System.UInt64> value)
    {
        Flag(output, value.HasValue);
        if (value.HasValue)
        { Write(output, value.Value); }
        Budget(output);
    }
    private static global::System.Nullable<System.UInt64> ReadNullableUInt64(ref ByteReader input)
    {
        return Flag(ref input) ? ReadUInt64(ref input) : null;
    }
    private static void Write(ByteWriter output, global::System.Nullable<System.Int32> value)
    {
        Flag(output, value.HasValue);
        if (value.HasValue)
        { Write(output, value.Value); }
        Budget(output);
    }
    private static global::System.Nullable<System.Int32> ReadNullableInt32(ref ByteReader input)
    {
        return Flag(ref input) ? ReadInt32(ref input) : null;
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.InteractionOption>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.InteractionOption> ReadOwnedListInteractionOption(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.InteractionOption[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadInteractionOption(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.PowerHistoryReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Interval);
        Write(output, value.Maximum);
        Write(output, Required(value.Dates));
        Write(output, Required(value.Series));
        Write(output, value.Monthly);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.PowerHistoryReport ReadPowerHistoryReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = Required(ReadOwnedListPowerHistoryDate(ref input));
        var field3 = Required(ReadOwnedListPowerHistorySeries(ref input));
        var field4 = ReadBoolean(ref input);
        return new global::OpenCiv2.Contracts.PowerHistoryReport(field0, field1, field2, field3) { Monthly = field4 };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.InteractionTextInput? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Label));
        Write(output, Required(value.InitialText));
        Write(output, value.MaximumLength);
        Write(output, value.SubmitChoice);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.InteractionTextInput ReadInteractionTextInput(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadString(ref input));
        var field1 = Required(ReadString(ref input));
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.InteractionTextInput(field0, field1, field2, field3);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.PlayerNotice? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Sequence);
        Write(output, value.Turn);
        Write(output, Required(value.Text));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.PlayerNotice ReadPlayerNotice(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUInt64(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = Required(ReadString(ref input));
        return new global::OpenCiv2.Contracts.PlayerNotice(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.LiveProvenance value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.LiveProvenance ReadLiveProvenance(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.LiveProvenance)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityResourceInfo? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Food);
        Write(output, value.FoodRequired);
        Write(output, value.FoodCapacity);
        Write(output, value.FoodIn);
        Write(output, value.FoodOut);
        Write(output, value.Shields);
        Write(output, value.ShieldSupport);
        Write(output, value.ShieldWaste);
        Write(output, value.Trade);
        Write(output, value.Corruption);
        Write(output, value.Luxury);
        Write(output, value.Science);
        Write(output, value.Tax);
        Write(output, value.Pollution);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityResourceInfo ReadCityResourceInfo(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        var field4 = ReadInt32(ref input);
        var field5 = ReadInt32(ref input);
        var field6 = ReadInt32(ref input);
        var field7 = ReadInt32(ref input);
        var field8 = ReadInt32(ref input);
        var field9 = ReadInt32(ref input);
        var field10 = ReadInt32(ref input);
        var field11 = ReadInt32(ref input);
        var field12 = ReadInt32(ref input);
        var field13 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.CityResourceInfo(field0, field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.PlayRates? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Tax);
        Write(output, value.Science);
        Write(output, value.Luxury);
        Write(output, value.Maximum);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.PlayRates ReadPlayRates(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.PlayRates(field0, field1, field2, field3);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityCitizenInfo? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Happy);
        Write(output, value.Unhappy);
        Write(output, value.ExcessUnhappy);
        Write(output, Required(value.Specialists));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityCitizenInfo ReadCityCitizenInfo(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = ReadInt32(ref input);
        var field3 = Required(ReadOwnedListInt32(ref input));
        return new global::OpenCiv2.Contracts.CityCitizenInfo(field0, field1, field2, field3);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityProductionInfo? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Item);
        Write(output, Required(value.Name));
        Write(output, value.Stock);
        Write(output, value.Cost);
        Write(output, value.Turns);
        Write(output, value.Automated);
        Write(output, value.UnitsOnly);
        Write(output, value.ImprovementsOnly);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityProductionInfo ReadCityProductionInfo(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        var field4 = ReadInt32(ref input);
        var field5 = ReadBoolean(ref input);
        var field6 = ReadBoolean(ref input);
        var field7 = ReadBoolean(ref input);
        return new global::OpenCiv2.Contracts.CityProductionInfo(field0, field1, field2, field3, field4, field5, field6, field7);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityTileInfo>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityTileInfo> ReadOwnedListCityTileInfo(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.CityTileInfo[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadCityTileInfo(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityFacilityInfo>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityFacilityInfo> ReadOwnedListCityFacilityInfo(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.CityFacilityInfo[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadCityFacilityInfo(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityUnitInfo>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityUnitInfo> ReadOwnedListCityUnitInfo(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.CityUnitInfo[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadCityUnitInfo(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CitySupportedUnitInfo>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CitySupportedUnitInfo> ReadOwnedListCitySupportedUnitInfo(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.CitySupportedUnitInfo[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadCitySupportedUnitInfo(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityRouteInfo>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityRouteInfo> ReadOwnedListCityRouteInfo(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.CityRouteInfo[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadCityRouteInfo(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityAttitudesReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Cities));
        Write(output, Required(value.Heading));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityAttitudesReport ReadCityAttitudesReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadOwnedListCityAttitudeRow(ref input));
        var field1 = Required(ReadAdvisorHeading(ref input));
        return new global::OpenCiv2.Contracts.CityAttitudesReport(field1, field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityStatusReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Cities));
        Write(output, Required(value.Heading));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityStatusReport ReadCityStatusReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadOwnedListCityStatusRow(ref input));
        var field1 = Required(ReadAdvisorHeading(ref input));
        return new global::OpenCiv2.Contracts.CityStatusReport(field1, field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.DemographicsReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Rows));
        Write(output, Required(value.Heading));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.DemographicsReport ReadDemographicsReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadOwnedListDemographicRow(ref input));
        var field1 = Required(ReadAdvisorHeading(ref input));
        return new global::OpenCiv2.Contracts.DemographicsReport(field1, field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.MilitaryLossReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Units));
        Write(output, Required(value.Heading));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.MilitaryLossReport ReadMilitaryLossReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadOwnedListMilitaryLossRow(ref input));
        var field1 = Required(ReadAdvisorHeading(ref input));
        return new global::OpenCiv2.Contracts.MilitaryLossReport(field1, field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.MilitaryReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Units));
        Write(output, Required(value.Heading));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.MilitaryReport ReadMilitaryReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadOwnedListMilitaryUnitRow(ref input));
        var field1 = Required(ReadAdvisorHeading(ref input));
        return new global::OpenCiv2.Contracts.MilitaryReport(field1, field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.ScienceAdvisorReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Research);
        Write(output, value.ResearchName);
        Write(output, value.Cost);
        Write(output, value.Progress);
        Write(output, value.Science);
        Write(output, value.ResearchTurns);
        Write(output, Required(value.Advances));
        Write(output, Required(value.Heading));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.ScienceAdvisorReport ReadScienceAdvisorReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadNullableInt32(ref input);
        var field1 = ReadString(ref input);
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        var field4 = ReadInt32(ref input);
        var field5 = ReadNullableInt32(ref input);
        var field6 = Required(ReadOwnedListScienceAdvanceRow(ref input));
        var field7 = Required(ReadAdvisorHeading(ref input));
        return new global::OpenCiv2.Contracts.ScienceAdvisorReport(field7, field0, field1, field2, field3, field4, field5, field6);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.TopCitiesReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Cities));
        Write(output, Required(value.Heading));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.TopCitiesReport ReadTopCitiesReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadOwnedListTopCityRow(ref input));
        var field1 = Required(ReadAdvisorHeading(ref input));
        return new global::OpenCiv2.Contracts.TopCitiesReport(field1, field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.TradeAdvisorReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Cities));
        Write(output, Required(value.Buildings));
        Write(output, value.Tax);
        Write(output, value.Science);
        Write(output, value.Upkeep);
        Write(output, value.ResearchTurns);
        Write(output, Required(value.Heading));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.TradeAdvisorReport ReadTradeAdvisorReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadOwnedListTradeCityRow(ref input));
        var field1 = Required(ReadOwnedListTradeBuildingRow(ref input));
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        var field4 = ReadInt32(ref input);
        var field5 = ReadInt32(ref input);
        var field6 = Required(ReadAdvisorHeading(ref input));
        return new global::OpenCiv2.Contracts.TradeAdvisorReport(field6, field0, field1, field2, field3, field4, field5);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.WondersReport? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Wonders));
        Write(output, Required(value.Heading));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.WondersReport ReadWondersReport(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadOwnedListWonderReportRow(ref input));
        var field1 = Required(ReadAdvisorHeading(ref input));
        return new global::OpenCiv2.Contracts.WondersReport(field1, field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CivilizationGoal value)
    {
        Write(output, value.Position);
        Write(output, value.Role);
        Write(output, value.Priority);
        Budget(output);
    }
    private static global::OpenCiv2.Core.CivilizationGoal ReadCivilizationGoal(ref ByteReader input)
    {
        var field0 = ReadMapPoint(ref input);
        var field1 = ReadSByte(ref input);
        var field2 = ReadSByte(ref input);
        return new global::OpenCiv2.Core.CivilizationGoal(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitType value)
    {
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitType ReadUnitType(ref ByteReader input)
    {
        var field0 = ReadByte(ref input);
        return new global::OpenCiv2.Contracts.UnitType(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitOrder value)
    {
        Write(output, (global::System.SByte)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitOrder ReadUnitOrder(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.UnitOrder)ReadSByte(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.ValueKind value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.ValueKind ReadValueKind(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.ValueKind)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandValue.Boolean? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandValue.Boolean ReadCommandValueBoolean(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadBoolean(ref input);
        return new global::OpenCiv2.Contracts.CommandValue.Boolean(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandValue.City? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandValue.City ReadCommandValueCity(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadCityTarget(ref input);
        return new global::OpenCiv2.Contracts.CommandValue.City(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandValue.Civilization? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandValue.Civilization ReadCommandValueCivilization(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadCivilizationSlot(ref input);
        return new global::OpenCiv2.Contracts.CommandValue.Civilization(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandValue.Integer? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandValue.Integer ReadCommandValueInteger(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.CommandValue.Integer(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandValue.Text? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Value));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandValue.Text ReadCommandValueText(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = Required(ReadString(ref input));
        return new global::OpenCiv2.Contracts.CommandValue.Text(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CommandValue.Unit? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CommandValue.Unit ReadCommandValueUnit(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUnitTarget(ref input);
        return new global::OpenCiv2.Contracts.CommandValue.Unit(field0);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.InteractionOption? value)
    {
        // Local record tags: absent, legacy text-only, illustrated. Older readers
        // reject tag 2 instead of silently dropping retained presentation metadata.
        output.U8(value is null ? (byte)0 : value.Illustration is null ? (byte)1 : (byte)2);
        if (value is null)
        { return; }
        Write(output, value.Value);
        Write(output, Required(value.Label));
        Write(output, Required(value.Detail));
        if (value.Illustration is { } art)
        {
            Require(art.IsValid, "invalid rule illustration");
            output.I32((int)art.Kind);
            output.I32(art.Index);
        }
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.InteractionOption ReadInteractionOption(ref ByteReader input)
    {
        byte tag = input.U8();
        Require(tag <= 2, "invalid interaction option tag");
        if (tag == 0)
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = Required(ReadString(ref input));
        RuleIllustration? art = tag == 2 ? new((RuleIllustrationKind)input.I32(), input.I32()) : null;
        Require(art is null || art.IsValid, "invalid rule illustration");
        return new global::OpenCiv2.Contracts.InteractionOption(field0, field1, field2) { Illustration = art };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.PowerHistoryDate>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.PowerHistoryDate> ReadOwnedListPowerHistoryDate(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.PowerHistoryDate[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadPowerHistoryDate(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.PowerHistorySeries>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.PowerHistorySeries> ReadOwnedListPowerHistorySeries(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.PowerHistorySeries[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadPowerHistorySeries(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityTileInfo? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Index);
        Write(output, value.Position);
        Write(output, value.Worked);
        Write(output, value.Available);
        Write(output, value.Food);
        Write(output, value.Shields);
        Write(output, value.Trade);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityTileInfo ReadCityTileInfo(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = ReadMapPoint(ref input);
        var field2 = ReadBoolean(ref input);
        var field3 = ReadBoolean(ref input);
        var field4 = ReadNullableInt32(ref input);
        var field5 = ReadNullableInt32(ref input);
        var field6 = ReadNullableInt32(ref input);
        return new global::OpenCiv2.Contracts.CityTileInfo(field0, field1, field2, field3, field4, field5, field6);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityFacilityInfo? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Item);
        Write(output, Required(value.Name));
        Write(output, value.Upkeep);
        Write(output, value.Expired);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityFacilityInfo ReadCityFacilityInfo(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = ReadInt32(ref input);
        var field3 = ReadBoolean(ref input);
        return new global::OpenCiv2.Contracts.CityFacilityInfo(field0, field1, field2, field3);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityUnitInfo? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Target);
        Write(output, value.Type);
        Write(output, value.Owner);
        Write(output, Required(value.Name));
        Write(output, value.Owned);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityUnitInfo ReadCityUnitInfo(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadNullableUnitTarget(ref input);
        var field1 = ReadUnitType(ref input);
        var field2 = ReadCivilizationSlot(ref input);
        var field3 = Required(ReadString(ref input));
        var field4 = ReadOwnUnit(ref input);
        return new global::OpenCiv2.Contracts.CityUnitInfo(field0, field1, field2, field3, field4);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CitySupportedUnitInfo? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Target);
        Write(output, value.Type);
        Write(output, value.Owner);
        Write(output, value.Position);
        Write(output, Required(value.Name));
        Write(output, value.Owned);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CitySupportedUnitInfo ReadCitySupportedUnitInfo(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUnitTarget(ref input);
        var field1 = ReadUnitType(ref input);
        var field2 = ReadCivilizationSlot(ref input);
        var field3 = ReadMapPoint(ref input);
        var field4 = Required(ReadString(ref input));
        var field5 = ReadOwnUnit(ref input);
        return new global::OpenCiv2.Contracts.CitySupportedUnitInfo(field0, field1, field2, field3, field4, field5);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityRouteInfo? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Partner);
        Write(output, Required(value.PartnerName));
        Write(output, value.Commodity);
        Write(output, value.Trade);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityRouteInfo ReadCityRouteInfo(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadNullableCityTarget(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.CityRouteInfo(field0, field1, field2, field3);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityAttitudeRow>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityAttitudeRow> ReadOwnedListCityAttitudeRow(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.CityAttitudeRow[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadCityAttitudeRow(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.AdvisorHeading? value)
    {
        output.U8(value is null ? (byte)0 : value.DateText is null ? (byte)1 : (byte)2);
        if (value is null)
        { return; }
        Write(output, value.Actor);
        Write(output, Required(value.Civilization));
        Write(output, Required(value.RulerTitle));
        Write(output, Required(value.Ruler));
        Write(output, Required(value.Government));
        Write(output, value.Year);
        if (value.DateText is { } date)
        { Write(output, date); }
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.AdvisorHeading ReadAdvisorHeading(ref ByteReader input)
    {
        byte tag = input.U8();
        Require(tag <= 2, "invalid advisor heading tag");
        if (tag == 0)
        { return null!; }
        var field0 = ReadCivilizationSlot(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = Required(ReadString(ref input));
        var field3 = Required(ReadString(ref input));
        var field4 = Required(ReadString(ref input));
        var field5 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.AdvisorHeading(field0, field1, field2, field3, field4, field5)
        { DateText = tag == 2 ? Required(ReadString(ref input)) : null };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityStatusRow>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CityStatusRow> ReadOwnedListCityStatusRow(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.CityStatusRow[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadCityStatusRow(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.DemographicRow>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.DemographicRow> ReadOwnedListDemographicRow(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.DemographicRow[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadDemographicRow(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.MilitaryLossRow>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.MilitaryLossRow> ReadOwnedListMilitaryLossRow(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.MilitaryLossRow[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadMilitaryLossRow(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.MilitaryUnitRow>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.MilitaryUnitRow> ReadOwnedListMilitaryUnitRow(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.MilitaryUnitRow[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadMilitaryUnitRow(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.ScienceAdvanceRow>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.ScienceAdvanceRow> ReadOwnedListScienceAdvanceRow(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.ScienceAdvanceRow[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadScienceAdvanceRow(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.TopCityRow>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.TopCityRow> ReadOwnedListTopCityRow(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.TopCityRow[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadTopCityRow(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.TradeCityRow>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.TradeCityRow> ReadOwnedListTradeCityRow(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.TradeCityRow[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadTradeCityRow(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.TradeBuildingRow>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.TradeBuildingRow> ReadOwnedListTradeBuildingRow(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.TradeBuildingRow[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadTradeBuildingRow(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.WonderReportRow>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.WonderReportRow> ReadOwnedListWonderReportRow(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.WonderReportRow[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadWonderReportRow(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitTarget value)
    {
        Write(output, value.Slot);
        Write(output, value.Token);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitTarget ReadUnitTarget(ref ByteReader input)
    {
        var field0 = ReadUnitSlot(ref input);
        var field1 = ReadUnitToken(ref input);
        return new global::OpenCiv2.Contracts.UnitTarget(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.PowerHistoryDate? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Turn);
        Write(output, value.Year);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.PowerHistoryDate ReadPowerHistoryDate(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.PowerHistoryDate(field0, field1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.PowerHistorySeries? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Civilization);
        Write(output, Required(value.Name));
        Write(output, Required(value.Values));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.PowerHistorySeries ReadPowerHistorySeries(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = Required(ReadOwnedListByte(ref input));
        return new global::OpenCiv2.Contracts.PowerHistorySeries(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::System.Nullable<OpenCiv2.Contracts.UnitTarget> value)
    {
        Flag(output, value.HasValue);
        if (value.HasValue)
        { Write(output, value.Value); }
        Budget(output);
    }
    private static global::System.Nullable<OpenCiv2.Contracts.UnitTarget> ReadNullableUnitTarget(ref ByteReader input)
    {
        return Flag(ref input) ? ReadUnitTarget(ref input) : null;
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.OwnUnit? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Slot);
        Write(output, value.Token);
        Write(output, value.Position);
        Write(output, value.Type);
        Write(output, value.MovesUsed);
        Write(output, value.Damage);
        Write(output, value.Orders);
        Write(output, value.Home);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.OwnUnit ReadOwnUnit(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadUnitSlot(ref input);
        var field1 = ReadUnitToken(ref input);
        var field2 = ReadMapPoint(ref input);
        var field3 = ReadUnitType(ref input);
        var field4 = ReadByte(ref input);
        var field5 = ReadByte(ref input);
        var field6 = ReadUnitOrder(ref input);
        var field7 = ReadNullableCitySlot(ref input);
        return new global::OpenCiv2.Contracts.OwnUnit(field0, field1, field2, field3, field4, field5, field6, field7);
    }
    private static void Write(ByteWriter output, global::System.Nullable<OpenCiv2.Contracts.CityTarget> value)
    {
        Flag(output, value.HasValue);
        if (value.HasValue)
        { Write(output, value.Value); }
        Budget(output);
    }
    private static global::System.Nullable<OpenCiv2.Contracts.CityTarget> ReadNullableCityTarget(ref ByteReader input)
    {
        return Flag(ref input) ? ReadCityTarget(ref input) : null;
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityAttitudeRow? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.City);
        Write(output, value.Owner);
        Write(output, Required(value.Name));
        Write(output, value.Size);
        Write(output, value.Attitude);
        Write(output, value.Happy);
        Write(output, value.Ordinary);
        Write(output, value.Unhappy);
        Write(output, Required(value.Specialists));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityAttitudeRow ReadCityAttitudeRow(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadCityTarget(ref input);
        var field1 = ReadCivilizationSlot(ref input);
        var field2 = Required(ReadString(ref input));
        var field3 = ReadInt32(ref input);
        var field4 = ReadCityAttitude(ref input);
        var field5 = ReadInt32(ref input);
        var field6 = ReadInt32(ref input);
        var field7 = ReadInt32(ref input);
        var field8 = Required(ReadOwnedListInt32(ref input));
        return new global::OpenCiv2.Contracts.CityAttitudeRow(field0, field1, field2, field3, field4, field5, field6, field7, field8);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityStatusRow? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.City);
        Write(output, Required(value.Name));
        Write(output, value.Food);
        Write(output, value.Shields);
        Write(output, value.Trade);
        Write(output, value.Production);
        Write(output, Required(value.ProductionName));
        Write(output, value.ShieldStock);
        Write(output, value.ShieldCost);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityStatusRow ReadCityStatusRow(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadCityTarget(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        var field4 = ReadInt32(ref input);
        var field5 = ReadInt32(ref input);
        var field6 = Required(ReadString(ref input));
        var field7 = ReadInt32(ref input);
        var field8 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.CityStatusRow(field0, field1, field2, field3, field4, field5, field6, field7, field8);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.DemographicRow? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Metric);
        Write(output, value.Value);
        Write(output, value.Rank);
        Write(output, value.Leader);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.DemographicRow ReadDemographicRow(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadDemographicMetric(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = ReadInt32(ref input);
        var field3 = ReadDemographicLeader(ref input);
        return new global::OpenCiv2.Contracts.DemographicRow(field0, field1, field2, field3);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.MilitaryLossRow? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Type);
        Write(output, Required(value.Name));
        Write(output, Required(value.Losses));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.MilitaryLossRow ReadMilitaryLossRow(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = Required(ReadOwnedListCivilizationLoss(ref input));
        return new global::OpenCiv2.Contracts.MilitaryLossRow(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.MilitaryUnitRow? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Type);
        Write(output, Required(value.Name));
        Write(output, value.Attack);
        Write(output, value.Defense);
        Write(output, value.Movement);
        Write(output, value.HitPoints);
        Write(output, value.Firepower);
        Write(output, value.Capacity);
        Write(output, Required(value.Abilities));
        Write(output, value.Owned);
        Write(output, value.InProduction);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.MilitaryUnitRow ReadMilitaryUnitRow(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        var field4 = ReadInt32(ref input);
        var field5 = ReadInt32(ref input);
        var field6 = ReadInt32(ref input);
        var field7 = ReadInt32(ref input);
        var field8 = Required(ReadOwnedListMilitaryAbility(ref input));
        var field9 = ReadInt32(ref input);
        var field10 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.MilitaryUnitRow(field0, field1, field2, field3, field4, field5, field6, field7, field8, field9, field10);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.ScienceAdvanceRow? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Advance);
        Write(output, Required(value.Name));
        Write(output, value.Category);
        Write(output, value.Epoch);
        Write(output, value.FirstDiscoverer);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.ScienceAdvanceRow ReadScienceAdvanceRow(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        var field4 = ReadBoolean(ref input);
        return new global::OpenCiv2.Contracts.ScienceAdvanceRow(field0, field1, field2, field3, field4);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.TopCityRow? value)
    {
        output.U8(value is null ? (byte)0 : value.Names is null ? (byte)1 : (byte)2);
        if (value is null)
        { return; }
        Write(output, Required(value.City));
        Write(output, value.Score);
        Write(output, Required(value.Wonders));
        if (value.Names is { } names)
        {
            Require(names.Wonders is not null && names.Wonders.Count == value.Wonders.Count, "invalid top city names");
            Write(output, Required(names.Civilization));
            Write(output, Required(names.Wonders));
        }
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.TopCityRow ReadTopCityRow(ref ByteReader input)
    {
        byte tag = input.U8();
        Require(tag <= 2, "invalid top city tag");
        if (tag == 0)
        { return null!; }
        var field0 = Required(ReadCityAttitudeRow(ref input));
        var field1 = ReadInt32(ref input);
        var field2 = Required(ReadOwnedListInt32(ref input));
        TopCityNames? names = tag == 2 ? new(Required(ReadString(ref input)), Required(ReadOwnedListString(ref input))) : null;
        Require(names is null || names.Wonders.Count == field2.Count, "invalid top city names");
        return new global::OpenCiv2.Contracts.TopCityRow(field0, field1, field2) { Names = names };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.TradeCityRow? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.City);
        Write(output, Required(value.Name));
        Write(output, value.Disorder);
        Write(output, value.Tax);
        Write(output, value.Science);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.TradeCityRow ReadTradeCityRow(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadCityTarget(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = ReadBoolean(ref input);
        var field3 = ReadNullableInt32(ref input);
        var field4 = ReadNullableInt32(ref input);
        return new global::OpenCiv2.Contracts.TradeCityRow(field0, field1, field2, field3, field4);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.TradeBuildingRow? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Building);
        Write(output, Required(value.Name));
        Write(output, value.Count);
        Write(output, value.Upkeep);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.TradeBuildingRow ReadTradeBuildingRow(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = ReadInt32(ref input);
        var field3 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.TradeBuildingRow(field0, field1, field2, field3);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.WonderReportRow? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Wonder);
        Write(output, value.Era);
        Write(output, Required(value.Name));
        Write(output, value.Destroyed);
        Write(output, value.Location);
        Write(output, value.CityName);
        Write(output, value.Owner);
        Write(output, Required(value.OwnerAdjective));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.WonderReportRow ReadWonderReportRow(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadInt32(ref input);
        var field1 = ReadInt32(ref input);
        var field2 = Required(ReadString(ref input));
        var field3 = ReadBoolean(ref input);
        var field4 = ReadNullableCitySlot(ref input);
        var field5 = ReadString(ref input);
        var field6 = ReadCivilizationSlot(ref input);
        var field7 = Required(ReadString(ref input));
        return new global::OpenCiv2.Contracts.WonderReportRow(field0, field1, field2, field3, field4, field5, field6, field7);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityAttitude value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityAttitude ReadCityAttitude(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.CityAttitude)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.DemographicMetric value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.DemographicMetric ReadDemographicMetric(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.DemographicMetric)ReadInt32(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.DemographicLeader? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Civilization);
        Write(output, Required(value.Name));
        Write(output, value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.DemographicLeader ReadDemographicLeader(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadCivilizationSlot(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.DemographicLeader(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CivilizationLoss>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, Required(item)); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.CivilizationLoss> ReadOwnedListCivilizationLoss(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.CivilizationLoss[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Required(ReadCivilizationLoss(ref input)); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.MilitaryAbility>? value)
    {
        Count(output, value?.Count ?? -1);
        if (value is not null)
        { foreach (var item in value) { Write(output, item); } }
        Budget(output);
    }
    private static global::OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.MilitaryAbility> ReadOwnedListMilitaryAbility(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null!; }
        var values = new global::OpenCiv2.Contracts.MilitaryAbility[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadMilitaryAbility(ref input); }
        return new(values);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CivilizationLoss? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Civilization);
        Write(output, Required(value.Name));
        Write(output, value.Count);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CivilizationLoss ReadCivilizationLoss(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var field0 = ReadCivilizationSlot(ref input);
        var field1 = Required(ReadString(ref input));
        var field2 = ReadInt32(ref input);
        return new global::OpenCiv2.Contracts.CivilizationLoss(field0, field1, field2);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.MilitaryAbility value)
    {
        Write(output, (global::System.Int32)value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.MilitaryAbility ReadMilitaryAbility(ref ByteReader input)
    {
        return (global::OpenCiv2.Contracts.MilitaryAbility)ReadInt32(ref input);
    }
}
