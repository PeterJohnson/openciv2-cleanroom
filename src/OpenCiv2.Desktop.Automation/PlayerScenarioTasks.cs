using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

/// <summary>Trusted joint owner of one explicitly started ordinary step task and the
/// enabled scenario task set. Serialized calls never persist an interpreter stack.</summary>
internal sealed class PlayerScenarioTasks : IDisposable
{
    private readonly SinglePlayerGame game;
    private readonly Func<string, ScriptLimits, ScriptProfile, IScriptMachine> factory;
    private readonly PlayerStepSource definition;
    private DeclaredScenarioTasks? scenarios;
    private PlayerStepTask? player;
    private ClientIdentity? identity;
    private bool playerTurn = true, disposed;
    internal PlayerStepSource Definition => definition;
    internal ScriptStatus? PlayerStatus => player?.Status;
    internal string PlayerError => player?.Error ?? "";
    internal bool ScenarioActive => scenarios?.Active == true;
    internal bool ScenarioPaused => scenarios?.Paused == true;
    internal bool ScenarioFailed => scenarios?.Failed == true;
    internal bool ScenarioCancelled => scenarios?.Cancelled == true;
    internal bool HasScenarios => game.ScenarioScriptsEnabled;
    internal bool CanStartPlayer => !disposed && game.Ready && !game.Stopped && !game.Busy && game.NeedsInput
        && player?.Status is not (ScriptStatus.Running or ScriptStatus.Paused);
    internal bool AtCheckpoint => !disposed && player?.AtCheckpoint != false && scenarios?.AtCheckpoint != false;
    internal bool CanCapture => AtCheckpoint && (game.NativeScenarioId is null
        ? game.CanCaptureNativeOwnerWithPlayers(Players) : game.CanCaptureNativeScenarioOwnerWithPlayers(Players));
    internal OwnedList<CommandId> PlayerCommands => player?.SubmittedCommands ?? OwnedList<CommandId>.Empty;
    internal OwnedList<CommandId> ScenarioCommands => scenarios?.Commands ?? OwnedList<CommandId>.Empty;
    internal bool Retains(CommandId command) => PlayerCommands.Contains(command) || ScenarioCommands.Contains(command);
    private OwnedList<ClientIdentity> Players => new(identity is { } client ? [client] : []);

    internal PlayerScenarioTasks(SinglePlayerGame game, PlayerStepSource definition,
        Func<string, ScriptLimits, ScriptProfile, IScriptMachine> factory) : this(game, definition, factory, false)
    { }
    private PlayerScenarioTasks(SinglePlayerGame game, PlayerStepSource definition,
        Func<string, ScriptLimits, ScriptProfile, IScriptMachine> factory, bool restoring)
    {
        PlayerScenarioCheckpointCodec.ValidateSource(definition);
        this.game = game;
        this.definition = definition;
        this.factory = factory;
        if (!restoring && game.ScenarioScriptsEnabled)
        { scenarios = new(game, factory); }
    }
    internal void StartPlayer()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanStartPlayer)
        { return; }
        ReleasePlayer();
        var client = game.Bind(ControllerKind.Automation);
        identity = client.Identity;
        try
        {
            player = new(client, definition.Source, definition.StateVersion, new(Ticks: 10000),
                (source, limits) => factory(source, limits, ScriptProfile.PlayerSteps));
        }
        catch { ReleasePlayer(); throw; }
    }
    internal void TogglePlayerPause()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (player?.Status == ScriptStatus.Paused)
        { player.Resume(); }
        else
        { player?.Pause(); }
    }
    internal void CancelPlayer() { ObjectDisposedException.ThrowIf(disposed, this); player?.Cancel(); }
    internal void ToggleScenarioPause() { ObjectDisposedException.ThrowIf(disposed, this); scenarios?.TogglePause(); }
    internal void CancelScenarios() { ObjectDisposedException.ThrowIf(disposed, this); scenarios?.Cancel(); }
    internal void Tick()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (game.Busy || !game.NeedsInput)
        { return; }
        // Never switch away from an active step interpreter: another task could submit
        // a private choice and strand that interpreter beyond a durable boundary.
        if (player?.AtCheckpoint == false || scenarios?.EvaluatingStep != true
            && player?.Status == ScriptStatus.Running && (playerTurn || !ScenarioActive))
        {
            player!.Tick();
            if (player.AtCheckpoint)
            { playerTurn = false; }
        }
        else
        {
            scenarios?.Tick();
            if (scenarios?.EvaluatingStep != true)
            { playerTurn = true; }
        }
    }
    internal byte[] Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanCapture)
        { throw new InvalidOperationException("Player and scenario tasks require explicit settled checkpoints"); }
        var step = player?.Capture();
        var owner = game.CaptureNativeScenarioOwner(Players);
        var scenario = scenarios?.Capture(owner) ?? new DeclaredScenarioCheckpoint(owner, 0, new([]));
        return PlayerScenarioCheckpointCodec.Encode(new(scenario, definition, step, playerTurn));
    }
    internal (NativeSinglePlayerOwnerState Engine, byte[] Task) CaptureOrdinary()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!AtCheckpoint || scenarios is not null || !game.CanCaptureNativeOwnerWithPlayers(Players))
        { throw new InvalidOperationException("Ordinary player tasks require a supported engine and settled step"); }
        var step = player?.Capture();
        var owner = game.CaptureNativeOwner(Players);
        return (owner, PlayerScenarioCheckpointCodec.EncodeOrdinary(new(definition, step), owner));
    }
    internal static PlayerScenarioTasks RestoreOrdinary(NativeSinglePlayerOwnerRestoration restoration,
        NativeSinglePlayerOwnerState engine, OrdinaryPlayerCheckpoint saved, Func<string, ScriptLimits, ScriptProfile, IScriptMachine> factory)
    {
        PlayerScenarioCheckpointCodec.ValidateOrdinary(saved, engine);
        var staged = new PlayerScenarioTasks(restoration.Game, saved.Definition, factory, true);
        try
        { staged.RestorePlayer(restoration.Players, saved.Player); return staged; }
        catch { staged.Dispose(); throw; }
    }
    private void RestorePlayer(OwnedList<IPlayerClient> players, PlayerStepCheckpoint? saved)
    {
        if (saved is not null)
        {
            if (players.Count != 1 || players[0].Identity != saved.Identity)
            { throw new InvalidDataException("Saved ordinary task lease is missing"); }
            identity = saved.Identity;
            player = PlayerStepTask.Restore(players[0], definition.Source, definition.StateVersion,
                saved, (source, limits) => factory(source, limits, ScriptProfile.PlayerSteps));
        }
        else if (players.Count != 0)
        { throw new InvalidDataException("Unexpected ordinary task authority"); }
    }
    internal static PlayerScenarioTasks Restore(NativeScenarioOwnerRestoration restoration, PlayerScenarioCheckpoint saved,
        Func<string, ScriptLimits, ScriptProfile, IScriptMachine> factory)
    {
        PlayerScenarioCheckpointCodec.Validate(saved);
        var game = restoration.Game;
        var staged = new PlayerScenarioTasks(game, saved.Definition, factory, true) { playerTurn = saved.PlayerTurn };
        try
        {
            if (game.ScenarioScriptsEnabled)
            { staged.scenarios = DeclaredScenarioTasks.Restore(game, restoration.Scenarios, saved.Scenario, factory); }
            else if (restoration.Scenarios.Count != 0 || saved.Scenario.Tasks.Count != 0 || saved.Scenario.Owner.Authorizations.Count != 0)
            { throw new InvalidDataException("Disabled scenario has saved script authority"); }
            staged.RestorePlayer(restoration.Players, saved.Player);
            return staged;
        }
        catch { staged.Dispose(); throw; }
    }
    private void ReleasePlayer()
    {
        player?.Dispose();
        foreach (var command in PlayerCommands)
        { game.RetireCommand(command); }
        if (identity is { } client)
        { game.Revoke(client); }
        player = null;
        identity = null;
    }
    internal void PlayerControlChanged()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ReleasePlayer();
        playerTurn = true;
    }
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        try
        { ReleasePlayer(); }
        finally { scenarios?.Dispose(); scenarios = null; }
    }
}
