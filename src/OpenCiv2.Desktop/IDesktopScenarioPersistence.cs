using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

/// <summary>Optional scenario task persistence supplied by the automation host.</summary>
public interface IDesktopScenarioPersistence
{
    int MaximumBytes { get; }
    IDesktopScenarioRestore? Read(byte[] bytes);
    void Prepare(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation, Func<byte[], byte[]> archive);
    void PreparePlayer(SinglePlayerDesktopGame owner, DesktopPlayerSave save);
    IDesktopPlayerRestore ReadPlayer(byte[] bytes, NativeSinglePlayerOwnerState engine);
}

public delegate CoreSaveStatus DesktopPlayerSave(NativeSinglePlayerOwnerState engine, byte[] task);

public interface IDesktopPlayerRestore
{
    OwnedList<ClientIdentity> PlayerAuthorizations { get; }
    bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation);
    void Attach(SinglePlayerDesktopGame owner, NativeSinglePlayerOwnerRestoration restoration, DesktopPlayerSave save);
}

public interface IDesktopScenarioRestore
{
    NativeScenarioOwnerState Owner { get; }
    bool SupportsReplay { get; }
    OwnedList<ClientIdentity> PlayerAuthorizations { get; }
    bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation);
    void Attach(SinglePlayerDesktopGame owner, NativeScenarioOwnerRestoration restoration, SinglePlayerDesktopPresentation presentation, Func<byte[], byte[]> archive);
}
