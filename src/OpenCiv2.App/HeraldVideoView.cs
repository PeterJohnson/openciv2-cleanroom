using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.Base;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

public sealed record HeraldMovieMedia(HeraldPresentation Audience, string Identity, OwnedList<byte>? Video,
    OwnedList<byte>? Soundtrack, OwnedList<VideoFrameRange> Segments);

/// <summary>P10 authored greeting followed by one idle range; no decorative response substitution.</summary>
internal sealed class HeraldVideoView(IPresentationVideo? player,
    Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>>? decode) : DialogMovieView("herald", player, decode)
{
    internal void Show(DialogIdentity? identity, HeraldMovieMedia? content) => SetMedia(identity, content is null ? null
        : new(content.Identity, content.Audience.Caption, content.Video, content.Soundtrack, new(content.Segments.Take(2))));
}
