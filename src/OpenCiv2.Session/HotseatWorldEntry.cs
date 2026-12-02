using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.Session;

public sealed record HotseatWorldEntryServices(
    Action ResetSource,
    Func<LoadedContent> LoadContent,
    IWorldSizeInteraction? Size,
    Func<string?>? ChooseMap,
    PremadeWorldServices? Premade,
    WorldParameterServices Parameters,
    IHotseatOptionsInteraction Options,
    IHotseatRosterInteraction Roster,
    Action StopMenuSound,
    WorldGenerationOptions Generation,
    AccelerationOptions? Acceleration = null,
    int MaximumPlayers = 7,
    bool SimultaneousAvailable = false,
    CancellationToken Cancellation = default);

/// <summary>N04 §2 new-world actions with actual N01 options/tribes, W02 generation and F05/V01
/// initialization. One owner crosses the fresh-game boundary once. A declined chooser permits another
/// attempt on the same candidate; cancellation, failure or disposal ends the owner without rollback.
/// Success leaves an inactive configured world for session admission, not an authenticated player.</summary>
public sealed class HotseatWorldEntry : IDisposable
{
    private readonly SessionRuntime runtime;
    private readonly GameplayRandom random;
    private readonly string call;
    private readonly CalendarValues calendar;
    private readonly HotseatWorldEntryServices services;
    private SessionActivity? pin;
    private StartingPositions starts = new();
    private ulong attempt;
    private bool entering;
    private readonly List<StartingNotice> notices = [];
    public StartingPositions Starts => starts;
    public OwnedList<StartingNotice> Notices => new(notices);
    public bool Completed { get; private set; }
    public bool Cancelled { get; private set; }

    public HotseatWorldEntry(SessionRuntime runtime, GameplayRandom random, string call,
        CalendarValues calendar, HotseatWorldEntryServices services)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentException.ThrowIfNullOrEmpty(call);
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.ResetSource);
        ArgumentNullException.ThrowIfNull(services.LoadContent);
        ArgumentNullException.ThrowIfNull(services.Parameters);
        ArgumentNullException.ThrowIfNull(services.Parameters.Preferences);
        ArgumentNullException.ThrowIfNull(services.Options);
        ArgumentNullException.ThrowIfNull(services.Roster);
        ArgumentNullException.ThrowIfNull(services.StopMenuSound);
        ArgumentNullException.ThrowIfNull(services.Generation);
        services.Cancellation.ThrowIfCancellationRequested();
        this.runtime = runtime;
        this.random = random;
        this.call = call;
        this.calendar = calendar;
        this.services = services;
        runtime.PrepareNewGame();
        pin = runtime.PinWorld();
        try
        {
            services.ResetSource();
            runtime.World.Globals.Multiplayer = GameMode.Hotseat;
            runtime.World.Multiplayer.Saved.Introduced = default;
            runtime.World.Multiplayer.Saved.TurnTimeLimit = 0;
        }
        catch { Dispose(); throw; }
    }

    public bool TryEnter(NewWorldChoice choice)
    {
        if (Completed || Cancelled || entering)
        { throw new InvalidOperationException("This hotseat world entry cannot start another attempt"); }
        if (choice is not (NewWorldChoice.Random or NewWorldChoice.Premade or NewWorldChoice.Customize))
        { throw new ArgumentOutOfRangeException(nameof(choice)); }
        if (choice == NewWorldChoice.Premade)
        {
            ArgumentNullException.ThrowIfNull(services.ChooseMap);
            ArgumentNullException.ThrowIfNull(services.Premade);
            services.Premade.Validate();
        }
        else
        { ArgumentNullException.ThrowIfNull(services.Size); }
        if (choice == NewWorldChoice.Customize)
        { services.Parameters.Validate(); }
        entering = true;
        try
        {
            services.Cancellation.ThrowIfCancellationRequested();
            HotseatRosterSetup.RequireCandidate(runtime);
            string current = call + "/attempt/" + (attempt++).ToString(CultureInfo.InvariantCulture);
            runtime.Process.MultiplayerPreferences.HotseatMenu = (short)choice;
            var content = services.LoadContent();
            content.Labels?.Install(runtime.Process.Rules.Labels);
            var installer = new RuleInstaller(content.Rules, runtime.Process.Rules);
            installer.Load(true);
            RuleCompatibility.InstallUnitFlags(runtime.Process.Rules.Definitions, content.Rules);
            runtime.World.Events.Loaded = false;
            var source = WorldSource.Generated;
            bool selected;
            if (choice == NewWorldChoice.Premade)
            {
                var loaded = PremadeWorld.Load(runtime, ref starts, services.ChooseMap!(), services.Premade!);
                selected = loaded.HasValue;
                if (loaded is { } loadedSource)
                { source = loadedSource; }
            }
            else
            { selected = WorldSetupOperations.SelectSize(runtime, services.Size!); }
            if (!WorldSetupOperations.SelectParameters(runtime, random, current + "/parameters",
                    choice == NewWorldChoice.Customize, selected, services.Parameters))
            { return false; }
            var players = HotseatOptionsSetup.Select(runtime, random, current + "/options", source, calendar,
                services.Options, services.SimultaneousAvailable);
            if (!players.Accepted || !HotseatRosterSetup.Select(runtime, random, current + "/roster",
                    services.MaximumPlayers, players.PickOpponents, services.Roster))
            { return false; }
            _ = services.Parameters.Preferences.Write(PreferenceFiles.Capture(runtime.Process));
            installer.Advances(true);
            installer.Units(true);
            installer.Improvements(true);
            services.StopMenuSound();
            services.Cancellation.ThrowIfCancellationRequested();
            var compatibility = (services.Premade?.Source as ClassicPremadeWorldSource)?.MapBytes;
            WorldGeneration.Generate(runtime, ref starts, random, current + "/generation", services.Generation,
                source != WorldSource.Generated, compatibility);
            using (var initialization = new GeneratedGameInitialization(runtime, starts, random, current + "/initialize"))
            {
                do
                { services.Cancellation.ThrowIfCancellationRequested(); }
                while (!initialization.Poll(256));
            }
            if (players.Acceleration != 0)
            {
                using var acceleration = new GeneratedGameAcceleration(runtime, random, current + "/accelerate",
                    players.Acceleration - 1, services.Acceleration
                        ?? throw new InvalidOperationException("Generated acceleration requires its naming content"));
                try
                {
                    do
                    { services.Cancellation.ThrowIfCancellationRequested(); }
                    while (!acceleration.Poll());
                }
                finally { notices.AddRange(acceleration.Notices); }
            }
            var world = runtime.World;
            world.Globals.Multiplayer = GameMode.Hotseat;
            if (world.Multiplayer.ResumeCiv != 0)
            {
                world.Globals.PlayerCiv = unchecked((sbyte)world.Multiplayer.ResumeCiv);
                world.Multiplayer.LocalHuman = world.Globals.PlayerCiv;
            }
            Completed = true;
            Release();
            return true;
        }
        catch { Dispose(); throw; }
        finally { entering = false; }
    }

    private void Release() { pin?.Dispose(); pin = null; }
    public void Dispose() { Cancelled |= !Completed; Release(); }
}
