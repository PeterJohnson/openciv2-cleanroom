using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Core;
using OpenCiv2.Formats;

namespace OpenCiv2.Session;

/// <summary>N04 new-world entry's classic file adapter. Fresh scratch is cleared once;
/// each new-world attempt loads home rules and preserves any accepted imported map metadata.</summary>
public sealed class ClassicHotseatWorldEntry : IDisposable
{
    private readonly SessionRuntime runtime;
    private readonly ClassicFileState files;
    private readonly ClassicPremadeWorldSource? source;
    private readonly HotseatWorldEntry entry;
    public bool Completed => entry.Completed;
    public bool Cancelled => entry.Cancelled;
    public OwnedList<StartingNotice> Notices => entry.Notices;

    public ClassicHotseatWorldEntry(SessionRuntime runtime, ClassicFileState files, GameplayRandom random,
        string call, CalendarValues calendar, HotseatWorldEntryServices services)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(services);
        this.runtime = runtime;
        this.files = files;
        source = services.Premade?.Source as ClassicPremadeWorldSource;
        entry = new(runtime, random, call, calendar, services with
        {
            ResetSource = () => { files.PrepareNewWorld(); source?.PrepareNewWorld(); },
            LoadContent = () =>
            {
                files.Text.Working = files.Text.Search = files.Text.Home;
                return services.LoadContent();
            }
        });
    }

    public bool TryEnter(NewWorldChoice choice)
    {
        if (Completed || Cancelled)
        { throw new InvalidOperationException("This classic hotseat entry cannot start another attempt"); }
        try
        { return entry.TryEnter(choice); }
        finally
        {
            files.Starts = entry.Starts;
            if (source?.MapBytes is { } mapBytes && mapBytes.BelongsTo(runtime.World.Map))
            {
                files.RecordBytes = files.RecordBytes?.For(runtime.World.Lifetime)
                    ?? RecordCompatibility.Find(runtime.World.Lifetime) ?? new(runtime.World.Lifetime);
                files.RecordBytes.Attach(runtime.World.Lifetime);
                files.RecordBytes.Map = mapBytes;
            }
        }
    }

    public void Dispose() => entry.Dispose();
}
