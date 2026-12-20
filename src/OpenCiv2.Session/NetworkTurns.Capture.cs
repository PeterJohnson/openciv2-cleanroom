using System.Buffers.Binary;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    void INetworkDecisions.BarracksSound() => BarracksSound?.Invoke();

    void INetworkDecisions.PartisanSound(int newOwner, int oldOwner)
    {
        const int cue = (int)CombatSound.Infantry;
        if ((Local == newOwner || Local == oldOwner) && Effect(cue) is { } sound)
        { Draw?.Invoke(new(122, default, Sound: sound)); }
        if (oldOwner != Local && World.Globals.HumanPlayers.Contains(oldOwner))
        { CombatPacket(oldOwner, 122, [cue, 1, 0, 0, 0, 0]); }
    }

    void INetworkDecisions.PartisanNotice(CapturePartisansNotice notice) =>
        SendText(notice.OldOwner, 31, notice.LastCreation is { } slot ? slot.Value : -1, 0,
            [notice.Adjective, notice.CityName]);

    Func<bool> INetworkDecisions.CaptureStatus()
    {
        Synchronize();
        inbox.Header(255, 120);
        inbox.FlushThen(milliseconds, 5000);
        return () => !inbox.WaitingForFlush;
    }

    void INetworkDecisions.DrawSquare(int viewer, MapPoint point) =>
        CombatPacket(viewer, 114, [point.X, point.Y, 0, 0, 0, 0]);

    private string Label(int index, string fallback) => runtime.Process.Rules.Labels.Entries.ElementAtOrDefault(index) ?? fallback;

    private void SendText(int viewer, int kind, int a, int b, string[] strings, int? number = null)
    {
        List<byte> bytes = [];
        foreach (string value in strings)
        {
            bytes.AddRange(ClassicText.EncodeField(value));
            bytes.Add(0);
        }
        if (number is int argument)
        {
            byte[] field = new byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(field, argument);
            bytes.AddRange(field);
        }
        int[] fields = [kind, strings.Length, number.HasValue ? 1 : 0, a, b, 0];
        if (viewer == 255)
        { inbox.Send(255, Messages.EncodeArguments(106, fields, bytes.ToArray(), 0)); }
        else
        { CombatPacket(viewer, 106, fields, bytes.ToArray()); }
    }

    private static bool ReadText(ArgumentMessage message, int count, bool numeric, out string[] strings, out int number)
    {
        strings = new string[count];
        number = 0;
        if (message.Arguments[1] != count || message.Arguments[2] != (numeric ? 1 : 0))
        { return false; }
        var bytes = message.Payload.ToArray().AsSpan();
        for (int i = 0; i < count; ++i)
        {
            int size = bytes.IndexOf((byte)0);
            if (size is < 0 or >= 260)
            { return false; }
            strings[i] = ClassicText.DecodeField(bytes[..size]);
            bytes = bytes[(size + 1)..];
        }
        if (bytes.Length != (numeric ? 4 : 0))
        { return false; }
        if (numeric)
        { number = BinaryPrimitives.ReadInt32LittleEndian(bytes); }
        return true;
    }

    void INetworkDecisions.CaptureNotice(CaptureNotice notice, MapPoint center)
    {
        int viewer = notice.Viewer, slot = notice.City?.Value ?? -1;
        string city = notice.CityName, winner = notice.WinnerName, loser = notice.LoserName;
        switch (notice.Kind)
        {
            case CaptureNoticeKind.Incited:
                SendText(viewer, 94, 0, 0, [loser, city, winner]);
                return;
            case CaptureNoticeKind.AbandonedWonder:
            case CaptureNoticeKind.StillOneWonder:
                bool abandoned = notice.Kind == CaptureNoticeKind.AbandonedWonder;
                SendText(255, abandoned ? 20 : 75, notice.Improvement!.Value, abandoned ? 8 : 0, [city, loser, notice.ImprovementName!]);
                return;
            case CaptureNoticeKind.LostWonder:
                SendText(viewer, 26, notice.Improvement!.Value, 0, [city, notice.ImprovementName!, notice.ScopedWonder ? Label(243, "World") + " " : ""]);
                return;
            case CaptureNoticeKind.Capture:
                // C09 routes both branches' window invalidation to the old owner.
                CombatPacket(notice.OldOwner, 137, [slot, 0, 0, 0, 0, 0]);
                SendDecision(notice.OldOwner, 138, null);
                CombatPacket(viewer, 113, [center.X, center.Y, notice.NewOwner, 0, 0, 0]);
                CombatPacket(viewer, 114, [center.X, center.Y, 0, 0, 0, 0]);
                break;
        }
        int kind = notice.Kind switch
        {
            CaptureNoticeKind.Capture => 27,
            CaptureNoticeKind.WinnerAlly => 28,
            CaptureNoticeKind.LoserAlly => 29,
            _ => 30
        };
        string verb = notice.Restored ? Label(175, "recaptured") : Label(174, "captured");
        string[] words = kind == 28
            ? [city, winner, loser, verb, notice.Restored ? Label(177, "restored") : Label(176, "taken")]
            : [city, winner, loser, verb];
        SendText(viewer, kind, notice.NewOwner, slot, words, notice.NumericArgument);
    }

    void INetworkDecisions.TakenTechnology(TakenTechnologyNotice notice) =>
        SendText(notice.Victim, 99, notice.Advance, 0, [notice.CivilizationName, notice.AdvanceName]);

    private void ReceiveTakenTechnology(ArgumentMessage message)
    {
        int advance = message.Arguments[3];
        if ((uint)advance >= RuleLimits.Advances || !ReadText(message, 2, false, out var names, out _))
        { return; }
        QueuePopup(() => new EventText(new(Local, new([SinglePlayerDiplomacyPresentation.TakenText(Current(), names[0], names[1])])), recipient,
            ResearchIllustrations.For(runtime.Process.Rules.Definitions, ResearchTopic.Advance, advance)));
    }

    private void ReceiveCapture(ArgumentMessage message)
    {
        var a = message.Arguments;
        int kind = a[0];
        if (kind == 31)
        {
            // A later failed allocation leaves -1 even after successful placements.
            // The slot is presentation data and can precede the final state diff.
            if (a[3] < -1 || a[3] >= EntityLimits.Units || !ReadText(message, 2, false, out var names, out _))
            { return; }
            var saved = current;
            current = runtime.NetworkContext();
            try
            {
                presentation.Gameplay.Effects.Combat.Partisans.Notice(new(-1, Local, names[0], names[1],
                    a[3] == -1 ? null : new UnitSlot((ushort)a[3])));
            }
            finally { current = saved; }
            return;
        }
        bool conquest = kind is >= 27 and <= 30;
        if (!ReadText(message, conquest ? kind == 28 ? 5 : 4 : 3, conquest, out var text, out int number))
        { return; }
        CaptureNotice notice;
        if (conquest)
        {
            if ((uint)a[3] > 7 || a[4] < -1 || a[4] >= EntityLimits.Cities)
            { return; }
            if (kind == 27)
            { BarracksSound?.Invoke(); }
            var type = kind switch
            {
                27 => CaptureNoticeKind.Capture,
                28 => CaptureNoticeKind.WinnerAlly,
                29 => CaptureNoticeKind.LoserAlly,
                _ => CaptureNoticeKind.General
            };
            notice = new(type, a[4] < 0 ? null : new CitySlot((ushort)a[4]), a[3], -1, Local,
                text[0], text[1], text[2], number, text[3] == Label(175, "recaptured"));
        }
        else if (kind == 94)
        {
            SpySound?.Invoke();
            notice = new(CaptureNoticeKind.Incited, null, -1, Local, Local, text[1], text[2], text[0], 0, false);
        }
        else
        {
            if ((uint)a[3] >= runtime.Process.Rules.Definitions.Improvements.Length)
            { return; }
            var type = kind switch
            {
                20 => CaptureNoticeKind.AbandonedWonder,
                75 => CaptureNoticeKind.StillOneWonder,
                25 => CaptureNoticeKind.CapturedWonder,
                _ => CaptureNoticeKind.LostWonder
            };
            bool built = kind is 25 or 26;
            notice = new(type, null, -1, -1, Local, text[0], "", built ? "" : text[1], kind == 75 ? 1 : 0,
                false, a[3], built ? text[1] : text[2], built && text[2].Length > 0);
        }
        if (kind is 28 or 29 or 30)
        {
            QueuePopup(() =>
            {
                BarracksSound?.Invoke();
                string line = SinglePlayerCombatPresentation.CaptureText(Current(), notice);
                return new EventText(new(Local, new([line])), recipient,
                    capture: new(new((byte)Local), notice.City, notice.CityName));
            });
            return;
        }
        var previous = current;
        current = runtime.NetworkContext();
        try
        { presentation.Gameplay.Effects.Combat.Capture.Notice(notice); }
        finally { current = previous; }
    }
}
