using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>F04 §9 host file operations. Directory changes select provider state, not process cwd.</summary>
public sealed record ClassicAutosaveServices(IFileStorage Storage, Func<string, string, bool> Rename,
    Action<string> ChangeDirectory, Func<string> Label)
{
    // Only a session-owned continuation wrapper may store event state outside the classic image.
    internal bool IncludeEvents { get; init; } = true;
    internal Func<bool>? CanSave { get; init; }
}

/// <summary>Selected host directory and file services for local desktop autosaves.</summary>
public sealed record LocalAutosaveTarget(string Directory, ClassicAutosaveServices Services);

/// <summary>F04 §9, synchronous on the trusted session lane after upkeep and before movement.</summary>
public static class ClassicAutosave
{
    public static void Run(OperationContext context, ClassicFileState files, ClassicAutosaveServices services, int civilization)
        => Run(context, files, services, civilization, null);

    /// <summary>Owned hosts select an output directory independently of loaded content.
    /// Keep the content workspace intact and restore the output provider to that root.</summary>
    public static void Run(OperationContext context, ClassicFileState files, LocalAutosaveTarget target, int civilization)
    {
        ArgumentException.ThrowIfNullOrEmpty(target.Directory);
        Run(context, files, target.Services, civilization, target.Directory);
    }

    private static void Run(OperationContext context, ClassicFileState files, ClassicAutosaveServices services,
        int civilization, string? outputDirectory)
    {
        var world = context.World;
        if (!world.Globals.GameOptions.Autosave || services.CanSave?.Invoke() == false)
        { return; }
        if (world.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat) || world.Production.CivilizationTurnInProgress
            || world.PlayerPhaseActive)
        { throw new InvalidOperationException("Autosave requires completed local upkeep before movement"); }

        void Directory(string path)
        {
            if (outputDirectory is null)
            { files.Text.Working = path; }
            services.ChangeDirectory(path);
        }
        try
        {
            Directory(outputDirectory ?? files.ScenarioDirectory);
            if (civilization != world.Multiplayer.LocalHuman)
            { return; }
            files.Extension = ClassicGameFiles.SelectExtension(false, world.Globals.Multiplayer, files.Extension);
            byte[] name = ClassicText.EncodeField(OutcomeText.Leader(context, civilization).Split('\0')[0]);
            string stem = ClassicText.DecodeField(name.AsSpan(0, Math.Min(2, name.Length))).Trim(' ', '\t')
                + "_" + services.Label();
            string current = stem + files.Extension, backup = stem + "2" + files.Extension;
            if (world.Globals.Turn % 8 is >= 0 and <= 3)
            {
                _ = services.Storage.Remove(backup);
                _ = services.Rename(current, backup);
            }
            _ = ClassicGameFiles.SaveUpkeep(context, files, current, services.Storage, services.IncludeEvents);
        }
        finally
        { Directory(outputDirectory ?? files.Text.Home); }
    }
}
