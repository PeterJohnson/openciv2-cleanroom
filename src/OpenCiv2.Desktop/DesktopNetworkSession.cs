using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Network;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

/// <summary>Optional desktop adapter. Only the local player can open a task lease.</summary>
public interface INetworkPlayerTasks
{
    IPlayerClient Frontend { get; }
    bool Busy { get; }
    bool Stopped { get; }
    bool TaskSuspended { get; }
    bool CanStartTask { get; }
    IPlayerClient BindTask();
    void ReleaseTask(ClientIdentity identity);
    bool RetireCommand(CommandId command);
}

/// <summary>N01 Internet game. The native service, game runtime and generators belong to this process.</summary>
internal sealed class DesktopNetworkSession : INetworkSetup, IDesktopGame, INetworkPlayerTasks
{
    private readonly GameplayRandom random = new(unchecked((ulong)DateTime.UtcNow.Ticks), "network");
    private readonly string directory;
    private readonly string profileName;
    private readonly HashSet<string> chatProfiles;
    private readonly ClassicStorage preferences;
    private readonly Func<INetworkPlayerTasks, SessionPanel, IDesktopAutomation>? attachTask;
    private readonly ClassicFileState files = new();
    private SinglePlayerDesktopPresentation? view;
    private NetworkTurns? turns;
    private bool closeRequested;
    private InteractionSpec? intelligence;
    public bool TimerClosedWindows(InteractionSpec? current, out bool acknowledge)
    {
        acknowledge = false;
        if (!closeRequested)
        { return false; }
        closeRequested = false;
        acknowledge = current != null && (current.CityReport != null || ReferenceEquals(current, intelligence));
        return true;
    }
    public bool TakeCasualtyReview()
    {
        if (turns?.ReviewCasualties != true)
        { return false; }
        turns.ReviewedCasualties();
        return true;
    }
    private DesktopClassicGameplayContent? resources;
    private readonly DesktopLobby connection;
    private readonly SessionRuntime runtime;
    public IEnumerable<LobbyPlayer> Guests => connection.Lobby.Players.Skip(1).Where(p => p.Active == 1);
    public bool CanRetryAddress => connection.CanRetryAddress;
    public void RetryAddress(string remote) => connection.RetryAddress(remote, unchecked((uint)Environment.TickCount));
    public bool Rejecting => connection.Rejecting;
    public void Reject(ushort id) => connection.Reject(id, unchecked((uint)Environment.TickCount));
    private bool leaving;
    public bool Left { get; private set; }
    public void Leave() => leaving = true;
    public NetworkStart Setup { get; }

    public DesktopNetworkSession(string address, string name, string game, string? remote, uint now, bool lan, string directory, string? save, HashSet<string> chatProfiles,
        Func<INetworkPlayerTasks, SessionPanel, IDesktopAutomation>? attachTask)
    {
        if (save != null && !Path.GetExtension(save).Equals(".NET", StringComparison.OrdinalIgnoreCase) &&
            !Path.GetExtension(save).Equals(".SCN", StringComparison.OrdinalIgnoreCase))
        { throw new InvalidDataException("TCP/IP requires a classic .NET game or .SCN scenario."); }
        this.attachTask = attachTask;
        this.directory = directory;
        profileName = name;
        this.chatProfiles = chatProfiles;
        Directory.CreateDirectory(directory);
        preferences = new(directory);
        var rules = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        var content = SinglePlayerRules.Bind(GameplayContent.Builtin, new(rules));
        string home = NetworkScenarioFolder.Home(directory);
        var workspace = new TextWorkspace();
        LoadedContent LocalRules(ClassicStorage storage, TextFiles text)
        {
            if (!storage.Exists(files.Text.Search, "RULES.TXT"))
            { return content; }
            try
            {
                using var source = new OpenCiv2.Formats.Classic.TextReader(workspace, files.Text, text, TextCase.Ascii);
                var input = new RuleLoader(source, TextCase.Ascii).Load("RULES");
                return SinglePlayerRules.Bind(GameplayContent.Builtin, new(input));
            }
            catch (Exception error) when (error is TextException or RuleLoadException or ContentException)
            { throw new InvalidDataException($"Cannot install RULES.TXT. {error.Message}", error); }
        }
        NetworkScenarioContent? Resolve(NetworkGamePath request)
        {
            var folder = NetworkScenarioFolder.Find(directory, request);
            if (folder == null)
            { return null; }
            var storage = new ClassicStorage(folder.DirectoryPath);
            files.Text.Home = files.Text.Working = ClassicStorage.ClassicPath(home);
            files.ScenarioDirectory = files.Text.Search = ClassicStorage.ClassicPath(folder.DirectoryPath);
            files.RememberedSubdirectory = request.Subdirectory;
            files.LoadedFilename = request.Filename;
            var text = new TextFiles(new ClassicTextFiles(storage).Open);
            return new(LocalRules(storage, text), ClassicStorage.ClassicPath(folder.SelectedPath),
                files.Text.Extension, folder.HasBriefing ? () => new(workspace, files.Text, text, TextCase.Ascii) : null);
        }
        connection = new(address, name, game, remote, now,
            captureDirectory: Environment.GetEnvironmentVariable("OPENCIV2_NETWORK_CAPTURE"), lan: lan);
        runtime = new(new(), new(1));
        try
        {
            if (PreferenceFiles.Load(runtime.Process, new(1024, true), preferences) == PreferenceLoadStatus.Input)
            { throw new IOException("Could not read multiplayer preferences."); }
            string? sourceDirectory = save == null ? null : Path.GetDirectoryName(Path.GetFullPath(save));
            var storage = sourceDirectory == null ? null : new ClassicStorage(sourceDirectory);
            var text = storage == null ? null : new TextFiles(new ClassicTextFiles(storage).Open);
            if (storage != null)
            {
                bool installed = NetworkScenarioFolder.IsInstalled(directory, storage);
                files.Text.Home = ClassicStorage.ClassicPath(installed ? home : storage.Working);
                files.Text.Search = files.Text.Working = ClassicStorage.ClassicPath(storage.Working);
                if (installed)
                { content = LocalRules(storage, text!); }
                else if (storage.Exists(files.Text.Search, "RULES.TXT"))
                { throw new InvalidDataException($"Install the scenario and its rule table together in a folder under {home}."); }
            }
            Setup = new(runtime, connection.Inbox, connection.Lobby, remote == null,
                random, content)
            { ScenarioContent = Resolve };
            if (save != null && storage != null && text != null)
            {
                var input = new CoreLoadServices(storage, () => { }, storage.ChangeDirectory,
                    storage.Exists, ClassicStorage.PathEqual, () => content);
                if (Path.GetExtension(save).Equals(".SCN", StringComparison.OrdinalIgnoreCase))
                {
                    Setup.LoadScenario(ClassicStorage.ClassicPath(save), files, input,
                        (_, _) => new(Directory.EnumerateFiles(storage.Working)
                            .Where(item => Path.GetExtension(item).Equals(".ALT", StringComparison.OrdinalIgnoreCase))
                            .Select(item => Path.GetFileName(item))),
                        () => new(workspace, files.Text, text, TextCase.Ascii), GameplayContentForWorld);
                }
                else
                { Setup.Load(ClassicStorage.ClassicPath(save), files, input); }
                connection.Lobby.GamePath = NetworkScenarioFolder.Advertise(connection.Lobby.GamePath);
            }
        }
        catch
        {
            resources?.Dispose();
            runtime.Dispose();
            connection.Dispose();
            throw;
        }
    }

    public string? Pump(uint now)
    {
        connection.Phase = (short)Setup.Phase;
        string? status = connection.Pump(now);
        if (leaving)
        {
            if (connection.Error != null)
            { Left = true; }
            else if (status != null && !connection.Rejecting)
            {
                Setup.Leave(now);
                Setup.Poll(now);
                Left = !Setup.Canceling;
            }
            return "Leaving lobby…";
        }
        if (status == null || connection.Error != null)
        {
            return status;
        }
        Setup.Poll(now);
        if (Setup.Ready)
        {
            var world = runtime.World;
            return $"World received · Civilization {Setup.LocalCivilization} · {world.Map.Geometry.Width} × {world.Map.Geometry.Height} · {world.Entities.Units.End} units";
        }
        if (Setup.ChoiceFailure is { } reason)
        { return reason; }
        if (Setup.ReleasingChoice)
        { return "Waiting for the host to release the civilization…"; }
        if (Setup.CheckingPassword)
        {
            return Setup.WrongPassword ? "Incorrect password. Try again." : "Enter the civilization password.";
        }
        if (Setup.Choosing)
        {
            return Setup.AlreadyClaimed ? "That civilization was already chosen. Select another." :
                "Select a civilization and confirm your choice.";
        }
        return Setup.Phase switch
        {
            1 => "Waiting for civilization choices…",
            2 => "Preparing the world…",
            3 when runtime.World.Multiplayer.NetworkHost => "Sending the game rules…",
            3 when Setup.WorldReceived => "Waiting for the host to finish setup…",
            3 => "Joining a game in progress. Waiting for the host to send the world…",
            _ => status
        };
    }

    public LocalPasswordChange BeginPasswordChange() => turns!.BeginPasswordChange();
    public bool ResynchronizationPending => turns?.ResynchronizationPending == true;
    public bool CanResynchronize => turns?.CanResynchronize == true;
    public bool Resynchronize() => turns?.Resynchronize() == true;
    public bool CanTransfer => turns?.CanTransfer == true;
    public bool ScheduleTransfer() => turns?.ScheduleTransfer() == true;
    public string? Profile() => turns?.Profile();
    public bool CanEditOptions => turns?.CanEditOptions == true;
    public bool CanPropose => turns?.CanPropose == true;
    public bool Voting => turns?.Voting == true;
    public int TimerSeconds => turns!.TimerSeconds;
    public MultiplayerOptionChoices CurrentOptions => turns!.CurrentOptions;
    public NetworkQuestion? Question => turns?.Question;
    public Action? DismissServerTimeout { get; private set; }
    public string? VoteNotice => turns?.VoteNotice;
    public void AutoplayEscape() => turns?.AutoplayEscape();
    public bool BeginTimerChange() => turns?.BeginTimerChange() == true;
    public bool SubmitTimer(string text) => turns?.SubmitTimer(text) == true;
    public void CancelTimerChange() => turns?.CancelTimerChange();
    public bool ProposeOptions(MultiplayerOptionChoices choices) => turns!.ProposeOptions(choices, preferences);
    public void CancelVote() => turns!.CancelVote();
    public bool ReplyVote(NetworkQuestion question, bool accepted) => turns!.ReplyVote(question, accepted);
    public NetworkParley? Parley => turns?.Parley;
    public NetworkTurns.DragWatchdog? Drag => turns?.Drag;
    public NetworkChat? Chat => turns?.Chat;
    public string TimerText => turns?.TimerText ?? "";
    public string? ConnectionFailure => turns?.ConnectionFailure ?? connection.Error;
    public string? NetworkStatus => ConnectionFailure ?? turns?.TransferMessage ??
        turns?.ResynchronizationFailure ?? WaitingStatus();

    public bool SeatReleased => turns is { WaitingFor: not null, Stopped: false, Joining: false, Transferring: false } &&
        connection.Lobby.SeatReleased(runtime.World.Multiplayer.LocalHuman);

    private string? WaitingStatus()
    {
        if (turns?.WaitingFor is { } name)
        {
            if (SeatReleased)
            {
                return "The host released your civilization. Leave and rejoin to choose a seat.";
            }
            return $"Waiting for {name}…";
        }
        return turns?.LostPlayer is { } player ? $"{player} disconnected." : null;
    }
    public ILocalOptions? Options => turns;
    public EncyclopediaContext? PrepareEncyclopedia() => turns?.PrepareEncyclopedia();
    public EncyclopediaPages? PrepareEncyclopediaPages() =>
        resources != null && PrepareEncyclopedia() is { } context
            ? DesktopEncyclopedia.Classic(context, resources.Encyclopedia, ClassicBase.OpenCiv2) : null;
    public IPlayerClient? Player => turns?.Player;
    public bool Ready => turns != null;
    public bool Busy => runtime.HasPendingCommands;
    public bool Stopped => turns?.Stopped == true;
    public bool GameClosed => turns?.GameClosed == true;
    public bool CanSave => turns?.CanSave == true;
    public string SavePath => Path.Combine(files.RememberedSubdirectory.Length == 0 ? directory :
        files.ScenarioDirectory.Replace('\\', Path.DirectorySeparatorChar), $"Network-{Setup.LocalCivilization}.NET");
    public ManualSaveTarget ManualSave { get; } = new();
    public string ModeName => "TCP/IP Multiplayer";
    public int ScenarioScriptCount => 0;
    public bool ScenarioScriptsEnabled => false;
    private GameRuleIdentity? identity;
    public GameRuleIdentity RuleIdentity => identity ??= GameRuleIdentityContent.Create(GameplayContent.Builtin, runtime.Process.Rules.Definitions);
    public CoreSaveStatus Save()
    {
        if (!CanSave)
        {
            return CoreSaveStatus.Output;
        }
        try
        {
            Directory.CreateDirectory(directory);
            return turns!.SaveClassic(ManualSave.Resolve(SavePath), new ClassicStorage(directory), files, view!.Cursor);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return CoreSaveStatus.Output;
        }
    }
    public bool RetireCommand(CommandId command) => runtime.RetireCommand(command);
    public void MarkInstalled() { }
    private IPlayerClient Frontend => Player ?? throw new InvalidOperationException("Network seat is unavailable.");
    IPlayerClient INetworkPlayerTasks.Frontend => Frontend;
    public bool TaskSuspended => turns?.Joining == true || turns?.Transferring == true;
    public bool CanStartTask => !Stopped && !TaskSuspended && !Busy && Player?.ObserveSinglePlayer()?.CanAct == true;
    public IPlayerClient BindTask()
    {
        if (!CanStartTask)
        { throw new InvalidOperationException("Wait for local player input."); }
        return runtime.Bind(Frontend.Identity.Participant, ControllerKind.Automation);
    }
    public void ReleaseTask(ClientIdentity identity)
    {
        var primary = Frontend.Identity;
        if (identity.Kind == ControllerKind.Automation && identity.Runtime == primary.Runtime && identity.Session == primary.Session
            && identity.Participant == primary.Participant && identity.Controller != primary.Controller)
        { runtime.Revoke(identity.Controller); }
    }
    public IDesktopAutomation? AttachAutomation(SessionPanel panel, Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? fallback) =>
        attachTask?.Invoke(this, panel);

    private SinglePlayerGameplayContent GameplayContentForWorld()
    {
        var pack = ClassicContent.Builtin.Load();
        string home = Environment.CurrentDirectory;
        resources ??= new(ClassicGameplayResources.WithoutClassicFiles(home, new(home, home, home), "GAME", home, home));
        var basic = resources.Load(runtime, files.Starts, GameplayContent.Builtin, new(runtime.World.Map), false, nativeEvents: true);
        var definitions = NativeRules.Load(pack).Input.Definitions;
        basic.CityPreferences.Apply(NativeCityContent.LoadPreferences(pack, definitions, TextComparison.AsciiNameEqual).Update);
        return NativeGameplayText.Apply(basic, pack) with
        {
            Names = NativeCityContent.LoadNames(pack, definitions, TextComparison.AsciiNameEqual).Catalog,
            Ransom = new NativeRansomText(pack)
        };
    }

    public IDesktopGame Play(SinglePlayerDesktopPresentation presentation)
    {
        Setup.Dispose();
        view = presentation;
        var gameplay = GameplayContentForWorld();
        ParticipantId? seat = null;
        ParticipantId Recipient(int civilization) => civilization == Setup.LocalCivilization && seat.HasValue
            ? seat.Value : throw new InvalidOperationException("No local player for this decision.");
        var chatFiles = new DesktopChatFiles(directory, profileName, Setup.LocalCivilization);
        int historySize = chatFiles.Capacity();
        HallOfFame hall = Directory.Exists(directory) ? new(new ClassicStorage(directory)) : new(new BufferedHallStorage());
        turns = new(runtime, random, new(unchecked((ulong)DateTime.UtcNow.Ticks), "network/view"), gameplay,
            new(new(false), 0, 0, "", "Diplomat", ""), gameplay.Ransom!,
            current =>
            {
                var original = presentation.Create(runtime, current, Recipient, () => turns!.Gameplay);
                return original with
                {
                    Intelligence = visit => intelligence = original.Intelligence(visit),
                    Visit = visit => visit.Kind == CityEspionageVisitKind.Intelligence ? (intelligence = original.Visit(visit)) : original.Visit(visit)
                };
            }, Recipient,
            hall, connection.Inbox, connection.Lobby, Setup.Image);
        turns.Chat.Configure(historySize, chatFiles.History, chatFiles.Write, chatFiles.Macro,
            newGame: !Setup.Restored || Setup.ScenarioSetup, firstSession: chatProfiles.Add(chatFiles.DirectoryPath));
        turns.Draw += presentation.DrawRemote;
        turns.TradeSound += freight => presentation.PlayTrade(Setup.LocalCivilization, freight);
        turns.BarracksSound += () => presentation.PlayBarracks(Setup.LocalCivilization);
        turns.LargeExplosion += () => presentation.PlayLargeExplosion(Setup.LocalCivilization);
        turns.MediumExplosion += () => presentation.PlayMediumExplosion(Setup.LocalCivilization);
        turns.SpySound += () => presentation.PlaySpy(Setup.LocalCivilization);
        turns.ExpulsionSound += () => presentation.PlayExpulsion(Setup.LocalCivilization);
        turns.LossSound += sound => presentation.PlayLoss(Setup.LocalCivilization, sound);
        turns.TurnAnnounced += () => presentation.AnnounceTurn(Setup.LocalCivilization);
        turns.ShowServerTimeout = done => DismissServerTimeout = () =>
        {
            DismissServerTimeout = null;
            done();
        };
        turns.CloseTimerWindows += () => closeRequested = true;
        seat = runtime.AddParticipant(new((byte)Setup.LocalCivilization));
        turns.BindFrontend(seat.Value);
        if (Setup.RestoredCursor is { } cursor)
        {
            presentation.Cursor = cursor;
            return this;
        }
        foreach (ref var unit in runtime.World.Entities.Units.Scanned)
        {
            if (unit.Token.Occupied && unit.Owner.Value == Setup.LocalCivilization)
            {
                presentation.Cursor = unit.Position;
                break;
            }
        }
        return this;
    }

    public bool AdvanceOne()
    {
        bool changed = runtime.AdvanceOne();
        if (changed && !Busy && !Stopped)
        {
            turns!.Synchronize();
        }
        return changed;
    }

    public void NotifyExecutionBoundary() => PumpNetwork(null);
    public void NotifyExecutionBoundary(NetworkTurns.FoundingDraft draft) => PumpNetwork(draft);
    private void PumpNetwork(NetworkTurns.FoundingDraft? draft)
    {
        connection.Pump(unchecked((uint)Environment.TickCount));
        turns!.PumpClock(draft);
        if (connection.Error != null && !Stopped && !turns.Finishing)
        {
            turns!.RequestStop();
            runtime.Publish();
        }
    }

    public void Dispose()
    {
        if (turns != null)
        {
            PreferenceFiles.Save(runtime.Process, preferences);
            turns.Chat.LogSession();
        }
        turns?.Dispose();
        resources?.Dispose();
        Setup.Dispose();
        runtime.Dispose();
        connection.Dispose();
    }
}
