using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

public sealed record LaunchMovieMedia(LaunchPresentation Launch, string Identity, OwnedList<byte>? Video,
    OwnedList<byte>? Soundtrack = null, string? Diagnostic = null, string? UnavailableText = null);

internal sealed class LaunchVideoView(IPresentationVideo? player,
    Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>>? decode) : DialogMovieView("launch", player, decode)
{
    internal void Show(DialogIdentity? identity, LaunchMovieMedia? content) => SetMedia(identity, content is null ? null
        : new(content.Identity, "Spaceship launch",
            content.Video, content.Soundtrack, Diagnostic: content.Diagnostic, UnavailableText: content.UnavailableText));
}
