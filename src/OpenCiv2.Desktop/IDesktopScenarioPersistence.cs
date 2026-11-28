using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

/// <summary>Optional scenario task persistence supplied by the automation host.</summary>
public interface IDesktopScenarioPersistence
{
    int MaximumBytes { get; }
    IDesktopScenarioRestore? Read(byte[] bytes);
    void Prepare(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation);
}

public interface IDesktopScenarioRestore
{
    NativeScenarioOwnerState Owner { get; }
    bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation);
    void Attach(SinglePlayerDesktopGame owner, OwnedList<IScenarioClient> clients, SinglePlayerDesktopPresentation presentation);
}
