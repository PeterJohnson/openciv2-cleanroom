using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

/// <summary>N01 §§6–8. Fresh Internet game with the installed rules and ordinary names.</summary>
public sealed partial class NetworkStart : IDisposable
{
    private readonly MessageInbox inbox;
    private readonly NetworkLobby lobby;
    private readonly bool host;
    private readonly byte[] events = new byte[50000];
    private readonly GameplayRandom random;
    private readonly SessionRuntime runtime;
    private readonly RuleInstaller installer;
    private NetworkWorldImage image;
    private GeneratedGameInitialization? initialization;
    private int selected = -1;
    private int localCivilization;
    private int opponents;
    private enum Sent { World, Start, Rules, Tutorial, Ready }
    private Sent sent;
    private PeerTransport.Flush? flush;
    private NetworkPlayerInfo? ruler;
    public bool CheckingPassword { get; private set; }
    public bool Restored { get; private set; }
    public MapPoint? RestoredCursor { get; private set; }
    public bool WrongPassword { get; private set; }
    private bool waiting, choosing, mapReceived, fullReceived;
    private uint latestPoll, claimStart;
    private PeerTransport.Flush? cancellation;
    public string? ChoiceFailure { get; private set; }
    public bool AlreadyClaimed { get; private set; }
    public bool Canceling => cancellation != null;
    public int Phase { get; private set; }
    public bool WorldReceived => mapReceived && fullReceived;
    public bool OfferSimultaneousTutorial { get; set; }
    public bool TutorialPending { get; private set; }

    private bool BeginTutorial()
    {
        var world = runtime.World;
        TutorialPending = OfferSimultaneousTutorial && world.Globals.GameOptions.Tutorial
            && world.Multiplayer.Saved.Simultaneous;
        return TutorialPending;
    }

    public void AcknowledgeTutorial()
    {
        if (!TutorialPending)
        { return; }
        TutorialPending = OfferSimultaneousTutorial = false;
        if (!host)
        {
            inbox.SetupComplete = true;
            inbox.DispatchPaused = false;
        }
    }

    public bool Ready { get; private set; }
    public bool ReleasingChoice { get; private set; }
    public bool Choosing => choosing && !waiting && !CheckingPassword && !ReleasingChoice;
    // N01 §7. A saved network game can resume with just the host.
    public bool CanStart => host && ChoiceFailure == null && Phase == 0 &&
        lobby.Count >= (Restored && !ScenarioSetup ? 1 : 2) &&
        (!Restored || lobby.Count <= runtime.World.Globals.CivsAlive.With(0, false).Count);
    public int LocalCivilization => localCivilization;
    public NetworkWorldImage Image => image;

    public NetworkStart(SessionRuntime runtime, MessageInbox inbox, NetworkLobby lobby, bool host,
        GameplayRandom random, LoadedContent content)
    {
        this.runtime = runtime;
        this.inbox = inbox;
        this.lobby = lobby;
        this.host = host;
        this.random = random;
        runtime.PrepareNewGame();
        lobby.Membership = new Membership(runtime);
        var world = runtime.World;
        world.Globals.Multiplayer = GameMode.Tcp;
        world.Multiplayer.NetworkHost = host;
        world.Globals.Difficulty = Difficulty.Chieftain;
        world.Multiplayer.Saved.OpenGame = true;
        world.WorldSetup.Width = 80;
        world.WorldSetup.Height = 50;
        for (int i = 0; i < 5; i++)
        {
            world.WorldSetup.Parameters[i] = 1;
        }
        content.Labels?.Install(runtime.Process.Rules.Labels);
        installer = new RuleInstaller(content.Rules, runtime.Process.Rules);
        installer.Load(true);
        RuleCompatibility.InstallUnitFlags(runtime.Process.Rules.Definitions, content.Rules);
        image = new(new(80, 50), host) { Rules = new(runtime.Process.Rules, content.Rules) };
        if (host)
        {
            // All seven seats are available until the host chooses the roster.
            world.Globals.NumEnemies = 6;
            lobby.RunningGame = basic => NetworkGameDetails.Describe(basic, world, lobby.Count,
                Restored ? world.Map.Geometry.Width : world.WorldSetup.Width,
                Restored ? world.Map.Geometry.Height : world.WorldSetup.Height);
        }
        inbox.Dispatch += Dispatch;
        if (!host)
        { inbox.StartQueued += DrainWorld; }
    }

    private void DrainWorld()
    {
        // A single read can finish the map, start play and carry the first
        // priority update. Poll through StartCivilization before that update
        // can overtake the ordinary setup queue and hit the N02 setup gate.
        if (inbox.Depth == 0 && localCivilization > 0)
        { lobby.PollMessages?.Invoke(inbox.Ordinary + inbox.Priority); }
    }

    // F06 records the same claim word that N01 updates and N02 section 11
    // replaces. Keep the lobby bound across the transition into NetworkTurns.
    private sealed class Membership(SessionRuntime runtime) : ILobbyMembership
    {
        public ushort Claimed
        {
            get => unchecked((ushort)runtime.World.Multiplayer.Saved.ClaimedHumans);
            set => runtime.World.Multiplayer.Saved.ClaimedHumans = unchecked((short)value);
        }
        public byte Humans
        {
            get => StateConversion.EncodeCivilizations(runtime.World.Globals.HumanPlayers);
            set => runtime.World.Globals.HumanPlayers = StateConversion.DecodeCivilizations(value);
        }
    }

    private sealed class PresetSize(WorldSize size) : IWorldSizeInteraction
    {
        public WorldSizeChoice ChoosePreset(WorldSize rememberedPreset) => new WorldSizeChoice.Preset((int)size);
        public CustomSizeResponse ChooseCustom(string widthDefault, string heightDefault) => throw new InvalidOperationException();
    }

    /// <summary>F05. Commit the options before the first query or discovery response.</summary>
    public void ConfigureWorld(WorldSize size, Difficulty difficulty, int barbarians, bool randomTerrain, bool flat)
    {
        if (!host || Restored || Phase != 0 || lobby.Count != 1)
        { throw new InvalidOperationException("Configure a new world before admitting players."); }
        if (!Enum.IsDefined(size))
        { throw new ArgumentOutOfRangeException(nameof(size)); }
        if (!Enum.IsDefined(difficulty))
        { throw new ArgumentOutOfRangeException(nameof(difficulty)); }
        if (barbarians is < 0 or > 3)
        { throw new ArgumentOutOfRangeException(nameof(barbarians)); }
        WorldSetupOperations.SelectSize(runtime, new PresetSize(size));
        var world = runtime.World;
        world.Globals.Difficulty = difficulty;
        world.Globals.BarbarianActivity = (byte)barbarians;
        world.Globals.Rules = GameRules.Normal with { FlatWorld = flat };
        if (randomTerrain)
        { WorldSetupOperations.RandomizeParameters(runtime, random, "network/world"); }
        else
        {
            for (int i = 0; i < 5; i++)
            { world.WorldSetup.Parameters[i] = 1; }
        }
    }

    public void Load(string path, ClassicFileState files, CoreLoadServices services)
    {
        if (!host || Phase != 0 || lobby.Count != 1 || runtime.Active)
        {
            throw new InvalidOperationException("Select a save before admitting players.");
        }
        runtime.BeginClientSession(random, new PresentationRandom(0, "network/load"));
        try
        {
            var status = ClassicGameFiles.Load(runtime, files, path, services, "network/load");
            if (status != CoreLoadStatus.Success)
            {
                throw new InvalidDataException($"Cannot load this multiplayer save ({status}).");
            }
        }
        finally
        {
            runtime.EndClientSession();
        }
        var world = runtime.World;
        if (files.RecordBytes?.Globals?.Multiplayer is not (>= (byte)GameMode.Tcp and <= (byte)GameMode.Serial) || world.Multiplayer.ResumeCiv is < 1 or > 7 ||
            world.Globals.CivsAlive.With(0, false).Count == 0)
        {
            throw new InvalidDataException("Choose a classic network save with a surviving civilization.");
        }
        AcceptLoaded(files, 1);
        // F06 stores the host's U04 search origin separately from the N03 camera.
        RestoredCursor = world.Map.Geometry.InBounds(files.Cursor) ? files.Cursor : null;
    }

    public string? JoiningProfile()
    {
        if (host || !Choosing || lobby.Answer is not { } answer)
        { return null; }
        var world = runtime.World;
        int year = Restored ? world.Globals.Year : Calendar.Year(world.Globals.Turn, world.Globals, world.Scenario, GameplayContent.Builtin.Values.Calendar);
        bool monthly = world.Globals.Status.Scenario && world.Scenario.YearIncrement < 0;
        string date = CalendarText.Format(year, monthly, runtime.Process.Rules.Labels)
            ?? (monthly ? $"Month {year}" : $"{Math.Abs((long)year)} {(year < 0 ? "BC" : "AD")}");
        string summary = MultiplayerProfile.Format(world, null, date, answer.Game, MultiplayerProfile.Humans(lobby.Count) - 1, answer);
        if (Briefing != null)
        { return summary + "\n" + Briefing; }
        if (!ScenarioSetup)
        { return summary; }
        int end = world.Scenario.MaximumTurns == 0 ? 2000 : Calendar.Year(world.Scenario.MaximumTurns, world.Globals,
            world.Scenario, GameplayContent.Builtin.Values.Calendar);
        string finalDate = CalendarText.Format(end, monthly, runtime.Process.Rules.Labels) ?? end.ToString();
        return summary + $"\nEnds {finalDate} · Technology cost {world.Scenario.TechnologyParadigm}/10";
    }

    public IEnumerable<(int Leader, string Name)> Choices()
    {
        var leaders = runtime.Process.Rules.Leaders;
        if (Restored)
        {
            var world = runtime.World;
            for (int civ = 1; civ <= 7; civ++)
            {
                if (world.Globals.CivsAlive.Contains(civ) && !world.Globals.HumanPlayers.Contains(civ) &&
                    (lobby.Claimed & (1 << civ)) == 0)
                {
                    yield return (civ, $"{CivilizationText.Plural(world, runtime.Process.Rules, civ)} · {CivilizationText.Leader(world, runtime.Process.Rules, civ)} · {world.Civilizations[civ].CityCount} cities · {world.Civilizations[civ].MilitaryCount} military units");
                }
            }
            yield break;
        }
        for (int i = 0; i < leaders.Length; i++)
        {
            int color = leaders[i].Color;
            if (color is >= 1 and <= 7 && (lobby.Claimed & (1 << color)) == 0)
            {
                yield return (i, leaders[i].Plural.Text);
            }
        }
    }

    private void RequireSend(bool accepted, string description)
    {
        if (accepted)
        { return; }
        ChoiceFailure = $"Could not send {description} during network setup.";
        throw new IOException(ChoiceFailure);
    }

    private void Send(uint kind, int a, int b = 0) =>
        RequireSend(inbox.Send(255, Messages.EncodeArguments(kind, [a, b, 0, 0, 0, 0], [], 0)),
            kind == 37 ? "scenario event status" : "the game phase");

    // N03 §11. A negative custom entry toggles autoplay immediately and
    // leaves the timer chooser open, even if a preset is selected next.
    public int? CustomTimer(string text)
    {
        if (!host || Phase != 0 || Restored && !ScenarioSetup)
        { throw new InvalidOperationException("Timer setup is closed."); }
        return ParseTimer(runtime, text);
    }

    internal static int? ParseTimer(SessionRuntime runtime, string text)
    {
        int seconds;
        try
        { seconds = Formats.Classic.TextReader.ParseInteger(ClassicText.EncodeWindows1252(text)); }
        catch (ArgumentException) { return null; }
        if (seconds < 0)
        {
            ref var settings = ref runtime.World.Multiplayer.Saved;
            settings.AutoplayActive = !settings.AutoplayActive;
            settings.AutoplayTurns = unchecked((short)-seconds);
        }
        return seconds is >= 10 and <= 3600 ? seconds : null;
    }

    public int MaximumOpponents => 7 - lobby.Count;

    public void Start(bool simultaneous = false, int seconds = 0, int computerPlayers = 0, bool chatFromStart = false,
        bool doubleMovement = false, bool doubleProduction = false, Difficulty? scenarioDifficulty = null, bool showHumanStarts = false)
    {
        if (!CanStart)
        {
            throw new InvalidOperationException("Waiting for another player.");
        }
        if (seconds != 0 && seconds is < 10 or > 3600)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }
        if (computerPlayers < 0 || computerPlayers > MaximumOpponents)
        {
            throw new ArgumentOutOfRangeException(nameof(computerPlayers));
        }
        if (!Restored || ScenarioSetup)
        {
            var world = runtime.World;
            if (ScenarioSetup)
            {
                if (scenarioDifficulty is { } difficulty)
                {
                    if (!Enum.IsDefined(difficulty))
                    { throw new ArgumentOutOfRangeException(nameof(scenarioDifficulty)); }
                    world.Globals.Difficulty = difficulty;
                }
                world.Globals.GameOptions.Tutorial = world.Globals.Difficulty == Difficulty.Chieftain;
                world.Multiplayer.Saved.ResumeEvent = 1;
                world.Multiplayer.ResumeEvent = 1;
                world.Multiplayer.Saved.ResumeCiv = (byte)world.Multiplayer.LocalHuman;
                world.Multiplayer.ResumeCiv = world.Multiplayer.LocalHuman;
            }
            else
            {
                opponents = computerPlayers;
                world.Globals.NumEnemies = (byte)(lobby.Count + opponents - 1);
            }
            runtime.World.Multiplayer.Saved.DoubleMovement = doubleMovement;
            runtime.World.Multiplayer.Saved.DoubleProduction = doubleProduction;
            runtime.World.Multiplayer.Saved.ChatFromStart = chatFromStart;
            runtime.World.Multiplayer.Saved.ShowHumanStarts = (short)(showHumanStarts ? 1 : 0);
            runtime.World.Multiplayer.Saved.TurnTimeLimit = seconds * 1000;
            runtime.World.Multiplayer.Saved.Simultaneous = simultaneous;
        }
        RequireSend(lobby.PublishList(), "the player list");
        Phase = 1;
        Send(40, 1);
        inbox.ResetCounts();
        RequireSend(SendProfile(runtime, inbox, image, events, lobby.GamePath, 255), "the game profile");
        choosing = true;
    }

    internal static bool SendProfile(SessionRuntime runtime, MessageInbox inbox, NetworkWorldImage image,
        byte[] events, NetworkGamePath path, ushort destination)
    {
        image.CaptureJoin(runtime, events);
        var packets = image.JoinPackets();
        return packets.Length != 0 && inbox.Send(destination, path.Packet()) &&
            packets.All(packet => inbox.Send(destination, packet));
    }

    // N01 §§6,8. The list counts bit zero, but no player can choose it.
    public bool CheckAvailability()
    {
        if (!Choosing || host)
        { return Choosing; }
        if (Choices().Any())
        { return true; }
        FailChoice("No civilizations are available.");
        return false;
    }

    // N01 §6. After publishing PlayerInfo, cancellation must precede the
    // unlock. Before the server assigns an ID there is nothing to send.
    private bool leaving;
    public void Leave(uint now)
    {
        if (leaving || ChoiceFailure != null)
        { return; }
        leaving = true;
        flush?.Dispose();
        flush = null;
        if (host)
        {
            inbox.Header(255, 11);
            return;
        }
        if (lobby.Connection <= 0)
        { return; }
        inbox.Header(0, 50);
        if (localCivilization > 0 && !CheckingPassword)
        { lobby.RequestNation(localCivilization, Restored ? 0 : selected, true); }
        cancellation = inbox.BeginFlush(now, 180000);
    }

    private void FailChoice(string reason)
    {
        ChoiceFailure = reason;
        choosing = waiting = false;
        inbox.Header(0, 50);
        cancellation = inbox.BeginFlush(latestPoll, 180000);
    }

    public NetworkPlayerInfo RulerDefaults(int choice, bool? female = null, bool custom = false)
    {
        var world = runtime.World;
        int tribe = Restored ? world.Civilizations[choice].Tribe : choice;
        var leader = runtime.Process.Rules.Leaders[tribe];
        int gender = (female ?? (Restored && leader.Female)) ? 1 : 0;
        if (Restored)
        {
            return new(choice, tribe, gender, CivilizationText.Leader(world, runtime.Process.Rules, choice),
                world.Names[choice].CityStyle);
        }
        return new(leader.Color, tribe, gender, leader.Names[gender].Text, leader.CityStyle)
        {
            Plural = custom ? leader.Plural.Text : null,
            Adjective = custom ? leader.Adjective.Text : null,
            Titles = custom ? new(leader.Titles.Select(row => row[gender].Text)) : null
        };
    }

    public void Choose(int leader, string name)
    {
        if (Choosing && Choices().Any(c => c.Leader == leader))
        { ChooseRuler(leader, RulerDefaults(leader) with { Name = name }); }
    }

    public void ChooseRuler(int leader, NetworkPlayerInfo info)
    {
        if (!Choosing || !Choices().Any(c => c.Leader == leader))
        { return; }
        var original = RulerDefaults(leader);
        if (info.Leader != original.Leader || info.Civilization != original.Civilization ||
            info.Gender is < 0 or > 1 || info.Name.Length == 0 ||
            (info.Plural == null) != (info.Adjective == null) || info.Titles != null && info.Plural == null ||
            (Restored ? info.Plural != null || info.Style != original.Style : info.Style is < 0 or > 3))
        { throw new ArgumentException("Invalid ruler or city style for this civilization."); }
        _ = info.Packet();
        ruler = info;
        WrongPassword = false;
        selected = leader;
        waiting = true;
        AlreadyClaimed = false;
        // The existing-civilization client resets after sending. The host's
        // synchronous local reply must survive until CompleteChoice.
        if (host || !Restored)
        { inbox.ResetCounts(); }
        bool sentClaim = lobby.RequestNation(Restored ? leader : runtime.Process.Rules.Leaders[leader].Color, Restored ? 0 : leader);
        if (!host)
        { RequireSend(sentClaim, "the civilization request"); }
        if (!host && Restored)
        { inbox.ResetCounts(); }
        claimStart = Arithmetic.GameTicksFromMilliseconds(latestPoll);
    }

    private void CompleteChoice()
    {
        if (inbox.Received(39) != 0)
        {
            AlreadyClaimed = true;
            waiting = false;
            return;
        }
        if (inbox.Received(38) == 0)
        {
            if (!host && unchecked((int)(Arithmetic.GameTicksFromMilliseconds(latestPoll) - claimStart)) >= lobby.TimeoutSeconds * 60)
            { FailChoice("The host did not answer the civilization request."); }
            return;
        }
        var world = runtime.World;
        var info = ruler!;
        localCivilization = info.Civilization;
        if (Restored)
        {
            world.Globals.TurnCiv = (sbyte)selected;
            world.Globals.GameOptions.Tutorial = false;
            if (world.Multiplayer.Passwords.Pending[selected])
            {
                CheckingPassword = true;
                waiting = false;
                return;
            }
        }
        world.Globals.PlayerCiv = (sbyte)localCivilization;
        world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(localCivilization);
        world.Multiplayer.LocalHuman = localCivilization;
        Apply(runtime, info, Restored, localChoice: true);
        if (host)
        {
            lobby.Assign(0, localCivilization);
        }
        else
        {
            RequireSend(inbox.Send(0, info.Packet()), "the player information");
            inbox.ResetCounts();
        }
        choosing = waiting = false;
    }

    public void ReplyPassword(string? value)
    {
        if (!CheckingPassword)
        {
            throw new InvalidOperationException("No civilization password requested.");
        }
        var world = runtime.World;
        switch (LocalPasswordCheck.Reply(world, selected, value != null, value))
        {
            case LocalPasswordResult.Incorrect:
                WrongPassword = true;
                return;
            case LocalPasswordResult.Cancelled:
                // The guest's last LockData may still include its own reservation.
                // Wait for the host to release it before testing for an empty list.
                ReleasingChoice = !host;
                claimStart = Arithmetic.GameTicksFromMilliseconds(latestPoll);
                lobby.RequestNation(selected, 0, true);
                localCivilization = 0;
                break;
            case LocalPasswordResult.Accepted:
                CompleteChoice();
                break;
        }
        CheckingPassword = WrongPassword = false;
    }

    internal static void Apply(SessionRuntime runtime, NetworkPlayerInfo info, bool existing, bool localChoice = false)
    {
        int civ = info.Civilization;
        var world = runtime.World;
        ref var names = ref world.Names[civ];
        names.Leader = info.Name;
        ref var civilization = ref world.Civilizations[civ];
        var leader = runtime.Process.Rules.Leaders[existing ? civilization.Tribe : info.Leader];
        leader.Female = info.Gender != 0;
        if (existing)
        {
            // N01 §8. The existing-civilization chooser copies the name above.
            // Only receiving PlayerInfo changes a positive leader reference.
            // F06 may leave an installed label active for a shared tribe.
            civilization.Flags.FemaleLeader = leader.Female;
            if (!localChoice)
            { leader.LeaderName = leader.LeaderName with { Custom = true }; }
            return;
        }
        civilization.Tribe = (short)info.Leader;
        civilization.LeaderPortrait = (byte)(info.Leader + info.Gender * RuleLimits.Tribes);
        leader.LeaderName = leader.Names[info.Gender] with { Custom = true };
        names.CityStyle = unchecked((short)info.Style);
        if (info.Plural == null)
        { return; }
        names.Tribe = info.Plural;
        names.Adjective = info.Adjective!;
        leader.Plural = leader.Plural with { Custom = true };
        leader.Adjective = leader.Adjective with { Custom = true };
        var titles = new string[RuleLimits.Governments];
        for (int i = 0; i < titles.Length; i++)
        {
            var row = leader.Titles[i];
            titles[i] = info.Titles?[i] ?? row[info.Gender].Text;
            row[info.Gender] = row[info.Gender] with { Custom = true };
        }
        names.Titles = new(titles);
    }

    private void Dispatch(ushort sender, Message message)
    {
        if (host)
        {
            if (message.Header.Kind == 46 && Phase == 1)
            {
                var info = NetworkPlayerInfo.Decode(message);
                runtime.World.Globals.HumanPlayers = runtime.World.Globals.HumanPlayers.With(info.Civilization);
                Apply(runtime, info, Restored);
                if (!lobby.Assign(sender, info.Civilization))
                {
                    runtime.World.Globals.HumanPlayers = runtime.World.Globals.HumanPlayers.With(info.Civilization, false);
                    lobby.RequestNation(info.Civilization, info.Leader, true);
                    inbox.Header(sender, 12);
                    return;
                }
                inbox.Increment(48);
            }
            return;
        }
        if (sender != 0 || leaving || ChoiceFailure != null)
        {
            return;
        }
        switch (message.Header.Kind)
        {
            case 42 when ReleasingChoice && (lobby.Claimed & (1 << selected)) == 0:
                ReleasingChoice = false;
                break;
            case 6:
                lobby.GamePath = NetworkGamePath.Decode(message);
                break;
            case >= 23 and <= 30 or >= 33 and <= 36 or 51:
                image.ReceiveRules(runtime, message);
                break;
            case 37 when mapReceived:
                NetworkEvents.Receive(runtime.World.Events, image.Data[23].Backing, message);
                break;
            case 40:
                Phase = BinaryPrimitives.ReadInt32LittleEndian(message.Body.ToArray());
                break;
            // N01 §§6,10. A running host can broadcast another player's
            // event update during selection. Only MapStruct establishes the
            // map storage for our own full image. Profile chunks (8/9)
            // still precede MapStruct.
            case 9:
            case 7 when mapReceived:
            case 8:
                var arguments = Messages.DecodeArguments(Messages.Encode(message));
                var applied = image.ReceiveShared(arguments, (uint)inbox.Received(7), runtime);
                if (applied.Stop != ImageApplyStop.Complete)
                {
                    throw new InvalidDataException("Incomplete world image.");
                }
                if (message.Header.Kind == 9)
                {
                    if (lobby.GamePath is { Kind: > 0, Subdirectory.Length: > 0 } path && !PrepareScenario(path))
                    { return; }
                    Restored = lobby.GamePath.Kind == 2 || runtime.World.Multiplayer.Saved.ResumeCiv != 0 || Phase >= 2;
                    if (Restored)
                    {
                        MultiplayerOperations.RefreshPasswordFlags(ref runtime.World.Multiplayer);
                    }
                    choosing = true;
                }
                if (message.Header.Kind == 7)
                {
                    fullReceived = true;
                }
                break;
            case 10:
                image = image.ReceiveMap(Messages.DecodeArguments(Messages.Encode(message)), runtime);
                mapReceived = true;
                fullReceived = false;
                break;
            case 21 or 92 when mapReceived:
                image.ReceiveDifferences(runtime, message, () => { }, initial: !fullReceived);
                fullReceived |= image.InitialScanComplete;
                break;
            case 22 when WorldReceived && localCivilization > 0:
                runtime.World.Globals.PlayerCiv = (sbyte)localCivilization;
                runtime.World.Multiplayer.LocalHuman = localCivilization;
                runtime.World.Multiplayer.ResumeCiv = runtime.World.Multiplayer.Saved.ResumeCiv;
                runtime.World.Multiplayer.ResumeEvent = runtime.World.Multiplayer.Saved.ResumeEvent;
                inbox.ResetCounts();
                if (!Restored)
                { NewGameInitialization.ApplyPlayerPreferences(runtime); }
                inbox.DispatchPaused = BeginTutorial();
                inbox.SetupComplete = !TutorialPending;
                break;
            case 156 when inbox.SetupComplete:
                Ready = true;
                break;
        }
    }

    public void Poll(uint now)
    {
        latestPoll = now;
        if (cancellation != null)
        {
            if (cancellation.Poll(now) != null)
            {
                cancellation.Dispose();
                cancellation = null;
            }
            return;
        }
        if (leaving || ChoiceFailure != null)
        { return; }
        if (ReleasingChoice)
        {
            if (unchecked((int)(Arithmetic.GameTicksFromMilliseconds(now) - claimStart)) >= lobby.TimeoutSeconds * 60)
            {
                ReleasingChoice = false;
                FailChoice("The host did not release the civilization.");
            }
            return;
        }
        if (waiting)
        {
            CompleteChoice();
        }
        if (!host || Ready)
        {
            return;
        }
        if (flush != null)
        {
            FinishLaunch(now);
            return;
        }
        if (Phase == 1 && localCivilization != 0 && !CheckingPassword &&
            !lobby.Players.Skip(1).Any(p => p.Active == 1 && p.Civilization == -1))
        {
            Phase = 2;
            Send(40, Phase);
            RequireSend(lobby.PublishList(), "the player list");
            var world = runtime.World;
            world.Multiplayer.PlayerCount = lobby.Count;
            if (Restored)
            {
                PublishWorld(now);
                return;
            }
            world.Globals.NumEnemies = (byte)Math.Min(6, lobby.Count + opponents - 1);
            HotseatRosterSetup.SelectMultiplayerOpponents(runtime, random, "network/roster",
                HotseatRosterSetup.ChoosePlayerCount(runtime, 7, (_, _) => throw new InvalidOperationException()),
                false, (_, _, _) => throw new InvalidOperationException());
            installer.Advances(true);
            installer.Units(true);
            installer.Improvements(true);
            var hints = new StartingPositions();
            WorldGeneration.Generate(runtime, ref hints, random, "network/map", new(OpenCiv2.Base.Arithmetic.GameTicksFromMilliseconds(now)));
            image = new(world.Map.Geometry, true) { Rules = image.Rules };
            initialization = new(runtime, hints, random, "network/start", SynchronizeSetup);
        }
        if (initialization == null)
        {
            return;
        }
        runtime.World.FlushTileBatch = SynchronizeSetup;
        bool completed;
        try
        {
            completed = initialization.Poll(256);
        }
        finally
        {
            runtime.World.FlushTileBatch = null;
        }
        if (completed)
        {
            initialization.Dispose();
            initialization = null;
            PublishWorld(now);
        }
    }

    private void PublishWorld(uint now)
    {
        NetworkEvents.Capture(runtime.World.Events, events);
        image.Capture(runtime, events);
        RequireSend(inbox.Send(255, image.Packet(ImageKind.MapHeader)) && image.SendFull(inbox, 255), "the world");
        sent = Sent.World;
        flush = inbox.BeginFlush(now, 5000);
    }

    // N01 §§7, 13. The desktop continues pumping the provider while ordinary
    // application packets wait. The original caller ignores any remaining count.
    private void FinishLaunch(uint now)
    {
        if (TutorialPending || (sent != Sent.Tutorial && flush!.Poll(now) == null))
        {
            return;
        }
        switch (sent)
        {
            case Sent.World:
                Send(37, runtime.World.Events.Loaded ? 1 : 0, runtime.World.Events.Collection.Count);
                RequireSend(inbox.Header(255, 22), "the starting civilization");
                sent = Sent.Start;
                flush = inbox.BeginFlush(now, 180000);
                break;
            case Sent.Start:
                inbox.ResetCounts();
                Phase = 3;
                Send(40, Phase);
                DoubleMovement.Apply(GameMode.Tcp, runtime.World.Multiplayer.Saved.DoubleMovement,
                    runtime.Process.Rules, _ => { });
                RequireSend(NetworkWorldImage.SendOptions(runtime, inbox, 255), "multiplayer options");
                RequireSend(image.SendRules(runtime, inbox, 255), "the rules tables");
                sent = Sent.Rules;
                flush = inbox.BeginFlush(now, 180000);
                break;
            case Sent.Rules:
                sent = Sent.Tutorial;
                if (BeginTutorial())
                { return; }
                goto case Sent.Tutorial;
            case Sent.Tutorial:
                RequireSend(inbox.Header(255, 156), "the ready signal");
                inbox.SetupComplete = true;
                sent = Sent.Ready;
                flush = inbox.BeginFlush(now, 5000);
                break;
            case Sent.Ready:
                flush = null;
                Ready = true;
                break;
        }
    }

    private void SynchronizeSetup()
    {
        image.Capture(runtime, events);
        image.Changes.Send(lobby.Count, false, false, 2, 0, () => 0, bytes => inbox.Send(255, bytes), _ => { });
    }

    public void Dispose()
    {
        inbox.StartQueued -= DrainWorld;
        inbox.Dispatch -= Dispatch;
        inbox.DispatchPaused = false;
        cancellation?.Dispose();
        flush?.Dispose();
        initialization?.Dispose();
    }
}
