using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

public sealed record EndingMovieMedia(EndingPresentation Ending, string Identity, OwnedList<byte>? Video,
    OwnedList<byte>? Soundtrack = null, string? Diagnostic = null, string? UnavailableText = null);

internal sealed class EndingVideoView(IPresentationVideo? player,
    Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>>? decode) : DialogMovieView("ending", player, decode)
{
    internal void Show(DialogIdentity? identity, EndingMovieMedia? content) => SetMedia(identity, content is null ? null
        : new(content.Identity, content.Ending.Kind == EndingKind.Defeat ? "Defeat" : "Arrival at Alpha Centauri",
            content.Video, content.Soundtrack, Diagnostic: content.Diagnostic, UnavailableText: content.UnavailableText));
}
